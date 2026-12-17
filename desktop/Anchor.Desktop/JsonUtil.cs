using System.Text.Json;

namespace Anchor.Desktop;

/// <summary>
/// Safe System.Text.Json accessors. TryGetProperty throws on Null/Undefined JsonElement.
/// </summary>
internal static class JsonUtil
{
    public static bool IsObject(JsonElement el) => el.ValueKind == JsonValueKind.Object;

    public static bool TryProp(JsonElement parent, string name, out JsonElement value)
    {
        value = default;
        if (parent.ValueKind != JsonValueKind.Object) return false;
        return parent.TryGetProperty(name, out value);
    }

    public static bool TryObject(JsonElement parent, string name, out JsonElement obj)
    {
        obj = default;
        if (!TryProp(parent, name, out var prop)) return false;
        if (prop.ValueKind != JsonValueKind.Object) return false;
        obj = prop;
        return true;
    }

    public static bool TryArray(JsonElement parent, string name, out JsonElement arr)
    {
        arr = default;
        if (!TryProp(parent, name, out var prop)) return false;
        if (prop.ValueKind != JsonValueKind.Array) return false;
        arr = prop;
        return true;
    }

    public static bool TryBool(JsonElement parent, string name, out bool value)
    {
        value = false;
        if (!TryProp(parent, name, out var prop)) return false;
        if (prop.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
        value = prop.GetBoolean();
        return true;
    }

    public static string? TryString(JsonElement parent, string name)
    {
        if (!TryProp(parent, name, out var prop)) return null;
        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : null;
    }

    public static bool TryInt(JsonElement parent, string name, out int value)
    {
        value = 0;
        if (!TryProp(parent, name, out var prop) || prop.ValueKind != JsonValueKind.Number) return false;
        value = prop.GetInt32();
        return true;
    }

    public static bool TryDouble(JsonElement parent, string name, out double value)
    {
        value = 0;
        if (!TryProp(parent, name, out var prop) || prop.ValueKind != JsonValueKind.Number) return false;
        value = prop.GetDouble();
        return true;
    }
}
