namespace FleshAndFear.Show;

/// <summary>
/// The words for how a need feels, shown over its gauge.
/// </summary>
public static class Feelings
{
    /// <summary>
    /// How someone with this much water feels.
    /// </summary>
    public static string Water(float water) => water switch
    {
        <= 0 => "Dried out",
        <= 10 => "Dehydrated",
        <= 25 => "Parched",
        <= 50 => "Thirsty",
        _ => "Not thirsty",
    };

    /// <summary>
    /// How someone this cold or hot feels.
    /// </summary>
    public static string Heat(float heat) => heat switch
    {
        <= -75 => "Freezing",
        <= -40 => "Cold",
        >= 75 => "Heatstroke",
        >= 40 => "Hot",
        _ => "Comfortable",
    };

    /// <summary>
    /// Where the temperature goes, as a sentence of its own.
    /// </summary>
    public static string Trend(Trend trend) => trend switch
    {
        Show.Trend.Warming => ". Getting warmer",
        Show.Trend.Cooling => ". Getting colder",
        _ => "",
    };

    /// <summary>
    /// How a robot with this much heat runs.
    /// </summary>
    public static string Core(int heat) => heat switch
    {
        >= 100 => "about to shut down",
        > 50 => "overheating, slower",
        > 0 => "warm",
        _ => "cool",
    };

    /// <summary>
    /// Where a robot's heat goes, as a sentence of its own.
    /// </summary>
    public static string Core(Trend trend) => trend switch
    {
        Show.Trend.Warming => ". Rising",
        Show.Trend.Cooling => ". Falling: rain, water and cold cool it faster",
        _ => "",
    };

    /// <summary>
    /// What the cold left in someone, for the end of the temperature's tooltip: nothing for most people.
    /// </summary>
    public static string Cold(in NeedsReading reading) => reading.ColdStage switch
    {
        0 => "",
        1 => ". Getting used to the cold",
        2 => ". Used to the cold: feels it less, can light a fire in rain",
        3 => ". Hardened by the cold: can light a fire in a storm",
        _ => ". Veteran of the cold: can light a fire in any storm",
    } + (reading.ColdFear > 0 ? $". Fears the cold ({reading.ColdFear} %): good nights in company end it" : reading.ColdWorn ? ". Worn by the cold: needs rest by a fire" : "");

    /// <summary>
    /// How someone this stressed feels.
    /// </summary>
    public static string Stress(float stress) => stress switch
    {
        >= 90 => "Panicking",
        >= 70 => "Afraid",
        >= 40 => "Tense",
        _ => "Calm",
    };
}
