using System.Text.Json;

namespace Anchor.Desktop;

/// <summary>
/// Safe System.Text.Json accessors. TryGetProperty throws InvalidOperationException
/// when ValueKind is not Object (including Null/Undefined). Always gate on Object first.
/// </summary>
internal static class JsonUtil
{
    public static bool IsObject(JsonElement el) =>
        el.ValueKind == JsonValueKind.Object;

    public static bool IsArray(JsonElement el) =>
        el.ValueKind == JsonValueKind.Array;

    /// <summary>Object-gated TryGetProperty; never throws on Null/Undefined/non-object.</summary>
    public static bool TryProp(JsonElement parent, string name, out JsonElement value)
    {
        value = default;
        if (parent.ValueKind != JsonValueKind.Object) return false;
        try
        {
            return parent.TryGetProperty(name, out value);
        }
        catch (InvalidOperationException)
        {
            value = default;
            return false;
        }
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
        try
        {
            value = prop.GetBoolean();
            return true;
        }
        catch (InvalidOperationException)
        {
            value = false;
            return false;
        }
    }

    public static string? TryString(JsonElement parent, string name)
    {
        if (!TryProp(parent, name, out var prop)) return null;
        if (prop.ValueKind != JsonValueKind.String) return null;
        try
        {
            return prop.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    public static bool TryInt(JsonElement parent, string name, out int value)
    {
        value = 0;
        if (!TryProp(parent, name, out var prop) || prop.ValueKind != JsonValueKind.Number) return false;
        try
        {
            if (prop.TryGetInt32(out value)) return true;
            // Non-integer JSON numbers (e.g. 1.5) — truncate via double.
            if (prop.TryGetDouble(out var d) && d is >= int.MinValue and <= int.MaxValue)
            {
                value = (int)d;
                return true;
            }
        }
        catch (InvalidOperationException)
        {
            // fall through
        }

        value = 0;
        return false;
    }

    public static bool TryDouble(JsonElement parent, string name, out double value)
    {
        value = 0;
        if (!TryProp(parent, name, out var prop) || prop.ValueKind != JsonValueKind.Number) return false;
        try
        {
            return prop.TryGetDouble(out value);
        }
        catch (InvalidOperationException)
        {
            value = 0;
            return false;
        }
    }

    /// <summary>Safe array walk — empty if not an array.</summary>
    public static IEnumerable<JsonElement> EnumerateArraySafe(JsonElement arr)
    {
        if (arr.ValueKind != JsonValueKind.Array) yield break;
        JsonElement.ArrayEnumerator e;
        try
        {
            e = arr.EnumerateArray();
        }
        catch (InvalidOperationException)
        {
            yield break;
        }

        foreach (var item in e)
            yield return item;
    }
}
