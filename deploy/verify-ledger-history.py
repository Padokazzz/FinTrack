#!/usr/bin/env python3
"""Compare FinTrack movements with normalized statement data using a read-only snapshot."""

import argparse
import csv
import json
import subprocess
import sys
from collections import Counter, defaultdict
from datetime import date
from decimal import Decimal, InvalidOperation
from pathlib import Path
from uuid import UUID


LEDGER_SQL = """
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
WITH movements AS (
        SELECT t."AccountId" AS account_id, (t."Date" AT TIME ZONE 'UTC')::date AS day,
            CASE t."Type" WHEN 'Income' THEN t."Amount" WHEN 'Expense' THEN -t."Amount" END AS amount,
            a."Id" IS NOT NULL AND t."UserId" = a."UserId" AND t."Type" IN ('Income', 'Expense') AS valid
        FROM "Transactions" t LEFT JOIN "Accounts" a ON a."Id" = t."AccountId"
        UNION ALL
        SELECT t."FromAccountId", (t."Date" AT TIME ZONE 'UTC')::date, -t."Amount",
            a."Id" IS NOT NULL AND t."UserId" = a."UserId"
        FROM "Transfers" t LEFT JOIN "Accounts" a ON a."Id" = t."FromAccountId"
        UNION ALL
        SELECT t."ToAccountId", (t."Date" AT TIME ZONE 'UTC')::date, t."Amount",
            a."Id" IS NOT NULL AND t."UserId" = a."UserId"
        FROM "Transfers" t LEFT JOIN "Accounts" a ON a."Id" = t."ToAccountId"
    )
    SELECT json_build_object('account_id', "Id", 'opening', "InitialBalance", 'stored', "CurrentBalance")
    FROM "Accounts"
    UNION ALL
    SELECT json_build_object('account_id', account_id, 'date', day, 'amount', amount, 'valid', valid)
    FROM movements
;
COMMIT;
"""


def read_csv(path, fields):
    with path.open(encoding="utf-8-sig", newline="") as source:
        reader = csv.DictReader(source)
        if reader.fieldnames is None or len(reader.fieldnames) != len(fields) or set(reader.fieldnames) != set(fields):
            raise ValueError(f"{path}: cabeçalho esperado: {', '.join(fields)}")
        for row in reader:
            if None in row or any(value is None for value in row.values()):
                raise ValueError(f"{path}:{reader.line_num}: quantidade de colunas inválida")
            yield row


def money(value):
    amount = Decimal(value)
    if not amount.is_finite() or not -Decimal("1e16") < amount < Decimal("1e16") or amount != amount.quantize(Decimal(".01")):
        raise ValueError("Valores devem ser números finitos com até duas casas decimais")
    return amount


def read_statements(periods_path, movements_path):
    periods = {}
    for row in read_csv(periods_path, ("account_id", "start", "end", "opening_balance", "closing_balance")):
        account = str(UUID(row["account_id"]))
        start, end = date.fromisoformat(row["start"]), date.fromisoformat(row["end"])
        if start > end or account in periods:
            raise ValueError(f"Período inválido ou repetido para {account}")
        periods[account] = (start, end, money(row["opening_balance"]), money(row["closing_balance"]))

    if not periods:
        raise ValueError("Informe pelo menos um período de extrato")

    movements = defaultdict(Counter)
    for row in read_csv(movements_path, ("account_id", "date", "amount")):
        account = str(UUID(row["account_id"]))
        day = date.fromisoformat(row["date"])
        if account not in periods or not periods[account][0] <= day <= periods[account][1]:
            raise ValueError(f"Movimento de extrato fora do período declarado para {account}")
        movements[account][day, money(row["amount"])] += 1
    return periods, movements


def read_ledger():
    response = subprocess.run(
        ["psql", "-X", "-qAt", "--no-password", "-v", "ON_ERROR_STOP=1", "-f", "-"],
        input=LEDGER_SQL, text=True, stdout=subprocess.PIPE, check=True,
    )
    for line in response.stdout.splitlines():
        yield json.loads(line, parse_float=Decimal)


def compare(periods, statements, snapshot):
    accounts = {}
    recorded = defaultdict(Counter)
    findings = []

    def report(account, issue, **details):
        findings.append({"account_id": account, "issue": issue, **details})

    for row in snapshot:
        account = row["account_id"]
        if "opening" in row:
            accounts[account] = (money(row["opening"]), money(row["stored"]))
        elif not row["valid"]:
            report(account, "invalid_ledger_movement")
        else:
            recorded[account][date.fromisoformat(row["date"]), money(row["amount"])] += 1

    for account in sorted(accounts.keys() - periods.keys()):
        report(account, "missing_statement")
    for account in sorted(periods.keys() - accounts.keys()):
        report(account, "unknown_account")

    def subtotal(movements):
        return sum((amount * count for (_, amount), count in movements.items()), Decimal(0))

    def difference(account, issue, actual, expected):
        if actual != expected:
            report(account, issue, actual=format(actual, ".2f"), expected=format(expected, ".2f"))

    for account in sorted(accounts.keys() & periods.keys()):
        start, end, opening, closing = periods[account]
        initial, stored = accounts[account]
        ledger = recorded[account]
        expected = statements[account]
        before = Counter({movement: count for movement, count in ledger.items() if movement[0] < start})
        within = Counter({movement: count for movement, count in ledger.items() if start <= movement[0] <= end})
        after = sum(count for (day, _), count in ledger.items() if day > end)

        if before or after:
            report(account, "ledger_outside_statement", before=sum(before.values()), after=after)
        difference(account, "statement_does_not_close", opening + subtotal(expected), closing)
        difference(account, "opening_balance_mismatch", initial + subtotal(before), opening)
        difference(account, "closing_balance_mismatch", initial + subtotal(before) + subtotal(within), closing)
        difference(account, "stored_balance_mismatch", stored, initial + subtotal(ledger))

        for issue, unmatched in (("missing_in_fintrack", expected - within), ("missing_in_statement", within - expected)):
            for (day, amount), count in sorted(unmatched.items()):
                report(account, issue, date=day.isoformat(), amount=format(amount, ".2f"), count=count)

    return findings


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("periods", type=Path)
    parser.add_argument("movements", type=Path)
    args = parser.parse_args()
    try:
        periods, statements = read_statements(args.periods, args.movements)
        findings = compare(periods, statements, read_ledger())
    except (OSError, ValueError, InvalidOperation, subprocess.CalledProcessError) as error:
        print(f"Falha na verificação: {error}", file=sys.stderr)
        return 2
    print(json.dumps({"accounts_with_statements": len(periods), "findings": findings}, indent=2))
    return 1 if findings else 0


if __name__ == "__main__":
    sys.exit(main())
