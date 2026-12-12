namespace CrispCalc.Core;

public sealed record UnitDef(string Key, string Name, decimal ToBaseFactor, decimal FromBaseFactor, bool IsTemperature = false);
public sealed record UnitCategory(string Key, string Name, IReadOnlyList<UnitDef> Units);

public static class UnitConverterEngine
{
    public static IReadOnlyList<UnitCategory> Categories { get; } = Build();

    public static UnitCategory GetCategory(string key) => Categories.First(c => c.Key == key);

    public static decimal Convert(string categoryKey, string fromKey, string toKey, decimal value)
    {
        var cat = GetCategory(categoryKey);
        var from = cat.Units.First(u => u.Key == fromKey);
        var to = cat.Units.First(u => u.Key == toKey);

        if (categoryKey == "temperature")
        {
            decimal celsius = from.Key switch
            {
                "C" => value,
                "F" => (value - 32m) * 5m / 9m,
                "K" => value - 273.15m,
                _ => value
            };
            return to.Key switch
            {
                "C" => celsius,
                "F" => celsius * 9m / 5m + 32m,
                "K" => celsius + 273.15m,
                _ => celsius
            };
        }

        // linear: value * from.ToBaseFactor gives base, then / to.ToBaseFactor gives target
        decimal baseValue = value * from.ToBaseFactor;
        return baseValue / to.ToBaseFactor;
    }

    private static IReadOnlyList<UnitCategory> Build()
    {
        return new List<UnitCategory>
        {
            new("length", "Länge", new List<UnitDef>
            {
                U("nm","Nanometer",0.000000001m), U("um","Mikrometer",0.000001m), U("mm","Millimeter",0.001m), U("cm","Zentimeter",0.01m),
                U("m","Meter",1m), U("km","Kilometer",1000m), U("in","Zoll",0.0254m), U("ft","Fuß",0.3048m), U("yd","Yard",0.9144m),
                U("mi","Meile",1609.344m), U("nmi","Seemeile",1852m)
            }),
            new("weight", "Gewicht & Masse", new List<UnitDef>
            {
                U("mg","Milligramm",0.000001m), U("g","Gramm",0.001m), U("kg","Kilogramm",1m), U("t","Tonne",1000m),
                U("oz","Unze",0.028349523125m), U("lb","Pfund",0.45359237m), U("st","Stein",6.35029318m)
            }),
            new("temperature", "Temperatur", new List<UnitDef>
            {
                new("C","Celsius",1,1,true), new("F","Fahrenheit",1,1,true), new("K","Kelvin",1,1,true)
            }),
            new("data", "Daten", new List<UnitDef>
            {
                U("bit","Bit",0.125m), U("B","Byte",1m),
                U("KB","KB (1000)",1000m), U("MB","MB (1000)",1000000m), U("GB","GB (1000)",1000000000m), U("TB","TB (1000)",1000000000000m),
                U("KiB","KiB (1024)",1024m), U("MiB","MiB (1024)",1048576m), U("GiB","GiB (1024)",1073741824m), U("TiB","TiB (1024)",1099511627776m)
            }),
            new("time", "Zeit", new List<UnitDef>
            {
                U("us","Mikrosekunden",0.000001m), U("ms","Millisekunden",0.001m), U("s","Sekunden",1m), U("min","Minuten",60m),
                U("h","Stunden",3600m), U("d","Tage",86400m), U("wk","Wochen",604800m), U("yr","Jahre",31536000m)
            }),
            new("speed", "Geschwindigkeit", new List<UnitDef>
            {
                U("mps","m/s",1m), U("kmh","km/h",1m/3.6m), U("mph","mph",0.44704m), U("kn","Knoten",0.514444m), U("mach","Mach",343m)
            }),
            new("area", "Fläche", new List<UnitDef>
            {
                U("mm2","mm²",0.000001m), U("cm2","cm²",0.0001m), U("m2","m²",1m), U("ha","Hektar",10000m), U("km2","km²",1000000m)
            }),
            new("volume", "Volumen", new List<UnitDef>
            {
                U("ml","ml",0.001m), U("l","l",1m), U("m3","m³",1000m), U("galus","Gallone (US)",3.785411784m), U("galuk","Gallone (UK)",4.54609m)
            })
        };
    }

    private static UnitDef U(string key, string name, decimal toBaseFactor) => new(key, name, toBaseFactor, 1m / toBaseFactor);
}
