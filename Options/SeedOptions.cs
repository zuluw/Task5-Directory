namespace Task5.Options;

public class SeedOptions
{
    public const string SectionName = "Seed";

    public bool Enabled { get; set; } = true;

    public int UserCount { get; set; } = 12;

    public int RandomSeed { get; set; } = 42;

    public string DefaultPassword { get; set; } = "Password1!";

    public string Locale { get; set; } = "en";
}
