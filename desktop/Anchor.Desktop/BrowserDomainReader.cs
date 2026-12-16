using System.Reflection;

namespace Anchor.Desktop;

/// <summary>
/// Reads Chrome/Edge address bar via UI Automation (reflection) and returns the domain only.
/// Never returns titles or full URLs. Compiles without UIAutomation assembly refs (Linux CI).
/// </summary>
internal static class BrowserDomainReader
{
    private static readonly string[] BrowserProcesses =
    {
        "chrome", "msedge", "msedgewebview2", "brave", "opera", "vivaldi"
    };

    private static readonly object Gate = new();
    private static bool _resolved;
    private static MethodInfo? _fromHandle;
    private static MethodInfo? _findFirst;
    private static PropertyInfo? _controlTypeProperty;
    private static PropertyInfo? _nameProperty;
    private static PropertyInfo? _automationIdProperty;
    private static object? _editControlType;
    private static object? _valuePatternId;
    private static MethodInfo? _tryGetPattern;
    private static PropertyInfo? _valueCurrent;
    private static ConstructorInfo? _propertyConditionCtor;
    private static ConstructorInfo? _andConditionCtor;
    private static ConstructorInfo? _orConditionCtor;
    private static object? _ignoreCase;
    private static object? _descendants;

    public static bool IsBrowser(string processName)
        => BrowserProcesses.Any(b => string.Equals(b, processName, StringComparison.OrdinalIgnoreCase));

    public static string? TryGetDomain(IntPtr hwnd)
    {
        try
        {
            if (hwnd == IntPtr.Zero) return null;
            EnsureAutomation();
            if (_fromHandle == null) return null;

            var element = _fromHandle.Invoke(null, new object[] { hwnd });
            if (element == null) return null;

            var address = FindAddressBar(element) ?? FindFirstEdit(element);
            if (address == null) return null;

            var raw = ReadValue(address);
            return DomainOnly(raw);
        }
        catch
        {
            return null;
        }
    }

    public static string? DomainOnly(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = raw.Trim();
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
                return uri.Host.ToLowerInvariant();
        }

        var slash = text.IndexOf('/');
        var hostPart = slash >= 0 ? text[..slash] : text;
        var q = hostPart.IndexOf('?');
        if (q >= 0) hostPart = hostPart[..q];
        hostPart = hostPart.Trim().TrimEnd('.').ToLowerInvariant();
        if (hostPart.Contains(' ') || hostPart.Length < 3) return null;
        if (!hostPart.Contains('.')) return null;
        return hostPart;
    }

    private static object? FindAddressBar(object element)
    {
        if (_findFirst == null || _andConditionCtor == null || _orConditionCtor == null) return null;
        var nameConds = new[]
        {
            MakePropertyCondition(_nameProperty, "Address and search bar"),
            MakePropertyCondition(_nameProperty, "Address bar"),
            MakePropertyCondition(_automationIdProperty, "addressEditBox"),
            MakePropertyCondition(_automationIdProperty, "urlbar-input")
        }.Where(c => c != null).Cast<object>().ToArray();
        if (nameConds.Length == 0) return null;

        var or = _orConditionCtor.Invoke(new object[] { nameConds });
        var edit = MakePropertyCondition(_controlTypeProperty, _editControlType);
        if (edit == null) return null;
        var and = _andConditionCtor.Invoke(new object[] { new[] { edit, or } });
        return _findFirst.Invoke(element, new[] { _descendants, and });
    }

    private static object? FindFirstEdit(object element)
    {
        if (_findFirst == null) return null;
        var edit = MakePropertyCondition(_controlTypeProperty, _editControlType);
        if (edit == null) return null;
        return _findFirst.Invoke(element, new[] { _descendants, edit });
    }

    private static object? MakePropertyCondition(PropertyInfo? prop, object? value)
    {
        if (prop == null || value == null || _propertyConditionCtor == null) return null;
        var automationProp = prop.GetValue(null);
        if (_ignoreCase != null && value is string)
            return _propertyConditionCtor.Invoke(new[] { automationProp, value, _ignoreCase });
        return _propertyConditionCtor.Invoke(new[] { automationProp, value });
    }

    private static string? ReadValue(object address)
    {
        try
        {
            if (_tryGetPattern != null && _valuePatternId != null)
            {
                var args = new object?[] { _valuePatternId, null };
                var ok = (bool)_tryGetPattern.Invoke(address, args)!;
                if (ok && args[1] != null && _valueCurrent != null)
                {
                    var current = _valueCurrent.GetValue(args[1]);
                    var valueProp = current?.GetType().GetProperty("Value");
                    return valueProp?.GetValue(current)?.ToString();
                }
            }

            var nameProp = address.GetType().GetProperty("Current")?.GetValue(address);
            return nameProp?.GetType().GetProperty("Name")?.GetValue(nameProp)?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static void EnsureAutomation()
    {
        if (_resolved) return;
        lock (Gate)
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                Assembly LoadUia(string name)
                {
                    try { return Assembly.Load(name); }
                    catch
                    {
                        var beside = Path.Combine(AppContext.BaseDirectory, name + ".dll");
                        if (File.Exists(beside)) return Assembly.LoadFrom(beside);
                        throw;
                    }
                }

                var client = LoadUia("UIAutomationClient");
                var types = LoadUia("UIAutomationTypes");
                var automationElement = client.GetType("System.Windows.Automation.AutomationElement");
                var controlType = types.GetType("System.Windows.Automation.ControlType");
                var propertyCondition = client.GetType("System.Windows.Automation.PropertyCondition");
                var andCondition = client.GetType("System.Windows.Automation.AndCondition");
                var orCondition = client.GetType("System.Windows.Automation.OrCondition");
                var treeScope = types.GetType("System.Windows.Automation.TreeScope");
                var valuePattern = client.GetType("System.Windows.Automation.ValuePattern");
                var flags = types.GetType("System.Windows.Automation.PropertyConditionFlags");

                _fromHandle = automationElement?.GetMethod("FromHandle", new[] { typeof(IntPtr) });
                _findFirst = automationElement?.GetMethod("FindFirst");
                _controlTypeProperty = automationElement?.GetProperty("ControlTypeProperty", BindingFlags.Public | BindingFlags.Static);
                _nameProperty = automationElement?.GetProperty("NameProperty", BindingFlags.Public | BindingFlags.Static);
                _automationIdProperty = automationElement?.GetProperty("AutomationIdProperty", BindingFlags.Public | BindingFlags.Static);
                _editControlType = controlType?.GetProperty("Edit", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                _descendants = treeScope == null ? null : Enum.Parse(treeScope, "Descendants");
                _ignoreCase = flags == null ? null : Enum.Parse(flags, "IgnoreCase");
                _propertyConditionCtor = propertyCondition?.GetConstructors()
                    .OrderByDescending(c => c.GetParameters().Length)
                    .FirstOrDefault();
                _andConditionCtor = andCondition?.GetConstructor(new[] { Type.GetType("System.Windows.Automation.Condition[]") ?? typeof(object[]) })
                    ?? andCondition?.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == 1);
                _orConditionCtor = orCondition?.GetConstructor(new[] { Type.GetType("System.Windows.Automation.Condition[]") ?? typeof(object[]) })
                    ?? orCondition?.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == 1);
                _valuePatternId = valuePattern?.GetProperty("Pattern", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                _tryGetPattern = automationElement?.GetMethod("TryGetCurrentPattern");
                _valueCurrent = valuePattern?.GetProperty("Current");
            }
            catch
            {
                // Domain extraction disabled; process name still used.
            }
        }
    }
}
