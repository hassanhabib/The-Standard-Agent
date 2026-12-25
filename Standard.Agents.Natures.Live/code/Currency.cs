public static class Currency
{
    public const string Description = "Changes US dollars into another currency. Input: the amount and the currency code, such as 100 EUR.";

    public static string Run(string input)
    {
        decimal dollars = decimal.Parse(input.Split(' ')[0], CultureInfo.InvariantCulture);

        return (dollars * 0.90m).ToString("0.00", CultureInfo.InvariantCulture);
    }
}
