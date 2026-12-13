using System.Globalization;
using System.Text;
using FinTrack.Application.DTOs.Transactions;
using FinTrack.Application.Interfaces.Services;

namespace FinTrack.Application.Services;

public static class TransactionCsv
{
    public static string FileName(int month, int year) => $"fintrack-{year:D4}-{month:D2}.csv";

    public static async Task<byte[]> GenerateAsync(ITransactionService transactions, Guid userId, int month, int year, CancellationToken cancellationToken)
    {
        var result = await transactions.GetFilteredAsync(
            userId, new TransactionFilterRequest { Month = month, Year = year }, cancellationToken);
        var csv = new StringBuilder("date,description,account,category,type,amount\r\n");

        foreach (var transaction in result.Value)
        {
            csv.Append(transaction.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(CsvCell(transaction.Description)).Append(',')
                .Append(CsvCell(transaction.AccountName)).Append(',')
                .Append(CsvCell(transaction.CategoryName)).Append(',')
                .Append(transaction.Type).Append(',')
                .Append(transaction.Amount.ToString("0.00", CultureInfo.InvariantCulture)).Append("\r\n");
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static string CsvCell(string value)
    {
        var trimmed = value.TrimStart();
        if (trimmed.StartsWith('=') || trimmed.StartsWith('+') || trimmed.StartsWith('-') ||
            trimmed.StartsWith('@') || value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n'))
        {
            value = "'" + value;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
