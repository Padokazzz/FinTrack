\set ON_ERROR_STOP on
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;

-- Include future-dated rows: the application applies them to CurrentBalance on creation.
-- A balance adjustment made through the current API has no corresponding ledger row.
WITH movements AS (
    SELECT t."AccountId" AS account_id,
           CASE t."Type" WHEN 'Income' THEN t."Amount" WHEN 'Expense' THEN -t."Amount" END AS delta,
           t."UserId" <> a."UserId" OR t."Type" NOT IN ('Income', 'Expense') AS needs_review
    FROM "Transactions" t
    JOIN "Accounts" a ON a."Id" = t."AccountId"

    UNION ALL

    SELECT t."FromAccountId", -t."Amount", t."UserId" <> a."UserId"
    FROM "Transfers" t
    JOIN "Accounts" a ON a."Id" = t."FromAccountId"

    UNION ALL

    SELECT t."ToAccountId", t."Amount", t."UserId" <> a."UserId"
    FROM "Transfers" t
    JOIN "Accounts" a ON a."Id" = t."ToAccountId"
),
totals AS (
    SELECT account_id,
           sum(delta) FILTER (WHERE NOT needs_review) AS movement_total,
           count(*) FILTER (WHERE needs_review) AS invalid_movements
    FROM movements
    GROUP BY account_id
),
reconciliation AS (
    SELECT a."Id" AS account_id, a."Type" AS account_type,
           a."CurrentBalance" AS stored_balance,
           a."InitialBalance" + coalesce(t.movement_total, 0) AS balance_from_records,
           coalesce(t.invalid_movements, 0) AS invalid_movements
    FROM "Accounts" a
    LEFT JOIN totals t ON t.account_id = a."Id"
)
SELECT account_id, account_type, stored_balance, balance_from_records,
       stored_balance - balance_from_records AS unexplained_delta, invalid_movements
FROM reconciliation
WHERE stored_balance <> balance_from_records OR invalid_movements > 0
ORDER BY account_id;

COMMIT;
