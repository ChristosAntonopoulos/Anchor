namespace POS.Application.Services.Money;

/// <summary>
/// Athens personal spending defaults. Categories live in the API so they can be changed later.
/// </summary>
public static class MoneyCategoryDefaults
{
    public sealed record DefaultCategory(string Name, string Icon, string Color, string Group, int SortOrder);

    public static readonly DefaultCategory[] All =
    [
        new("Groceries", "cart", "#7CB89A", "need", 10),
        new("Eating out", "restaurant", "#E0A36A", "want", 20),
        new("Coffee", "cafe", "#C4A574", "want", 30),
        new("Transport (OASA)", "bus", "#7AA2C8", "need", 40),
        new("Taxi", "car", "#8FB0C9", "need", 50),
        new("Fuel", "flash", "#D4B06A", "need", 60),
        new("Rent / housing", "home", "#A4CDBB", "need", 70),
        new("Utilities", "flash-outline", "#9BB8A8", "need", 80),
        new("Phone & internet", "phone-portrait", "#8AA8C4", "need", 90),
        new("Health & pharmacy", "medkit", "#ECA7A1", "need", 100),
        new("Gym & sports", "barbell", "#B4D2A2", "want", 110),
        new("Personal care", "person", "#C6B8E2", "need", 120),
        new("Clothing", "shirt", "#D4A0B8", "want", 130),
        new("Entertainment", "film", "#E8C582", "want", 140),
        new("Subscriptions", "repeat", "#A9B8D4", "want", 150),
        new("Gifts", "gift", "#E0B4C8", "want", 160),
        new("Education & growth", "book", "#9EC4C0", "want", 170),
        new("Travel", "airplane", "#8FBFB0", "want", 180),
        new("Savings", "wallet", "#B4D2A2", "savings", 190),
        new("Other", "ellipsis-horizontal", "#9AAEA2", "want", 200),
    ];
}
