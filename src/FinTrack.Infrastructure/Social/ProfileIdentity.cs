namespace FinTrack.Infrastructure.Social;

public static class ProfileIdentity
{
    public const int MaxInterests = 5;

    private static readonly HashSet<string> Interests =
    [
        "cafe", "livros", "musica", "jogos", "natureza", "tecnologia", "viagens", "arte",
        "pets", "esportes", "cozinha", "cinema", "aprendizado", "planejamento"
    ];

    public static bool AreValid(string[]? values) => values is null
        || (values.Length <= MaxInterests && values.All(Interests.Contains) && values.Distinct().Count() == values.Length);
}
