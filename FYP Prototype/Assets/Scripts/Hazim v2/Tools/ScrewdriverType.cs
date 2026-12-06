// Identity is independent of mesh names and tool sorting categories.
public enum ScrewdriverType { None = 0, Type1 = 1, Type2 = 2, Type3 = 3, Type4 = 4 }

public static class ScrewdriverTypeExtensions
{
    public static string ToDisplayName(this ScrewdriverType type)
    {
        switch (type)
        {
            case ScrewdriverType.Type1: return "Blue";
            case ScrewdriverType.Type2: return "Red";
            case ScrewdriverType.Type3: return "Yellow";
            case ScrewdriverType.Type4: return "Green";
            default: return "None";
        }
    }

    public static string ToScrewdriverName(this ScrewdriverType type)
    {
        return type == ScrewdriverType.None
            ? "Screwdriver"
            : $"{type.ToDisplayName()} Screwdriver";
    }
}
