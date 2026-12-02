using System.Runtime.InteropServices;
using System.Text.Json;
using Adhan.App.Services;
using Adhan.Core;
using Microsoft.Windows.Widgets;
using Microsoft.Windows.Widgets.Providers;
using WinRT;

namespace Adhan.App.Widgets;

/// <summary>Hosts the Windows Widgets board provider inside the running app.</summary>
internal static class WidgetServer
{
    // Must match the class id in Package.appxmanifest.
    private static readonly Guid ClassId = new("6B2F7E1A-9C43-4D5B-A0E8-3F1B7C9D2A64");

    private static PrayerWidgetProvider? _provider;
    private static uint _cookie;

    public static void Start()
    {
        try
        {
            _provider = new PrayerWidgetProvider();
            var factory = new ClassFactory(_provider);
            Marshal.ThrowExceptionForHR(CoRegisterClassObject(
                ClassId, factory, 0x4 /* local server */, 0x1 /* multiple use */, out _cookie));
        }
        catch (Exception e)
        {
            // The app works without the Widgets board.
            Log.Write(e);
            _provider = null;
        }
    }

    public static void UpdateAll() => _provider?.UpdateAll();

    public static void Stop()
    {
        if (_cookie != 0) _ = CoRevokeClassObject(_cookie);
        _cookie = 0;
    }

    [DllImport("ole32.dll")]
    private static extern int CoRegisterClassObject(
        [MarshalAs(UnmanagedType.LPStruct)] Guid classId,
        [MarshalAs(UnmanagedType.Interface)] IClassFactory factory,
        uint context,
        uint flags,
        out uint cookie);

    [DllImport("ole32.dll")]
    private static extern int CoRevokeClassObject(uint cookie);

    [ComImport, Guid("00000001-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IClassFactory
    {
        [PreserveSig]
        int CreateInstance(IntPtr outer, ref Guid interfaceId, out IntPtr instance);

        [PreserveSig]
        int LockServer(bool locked);
    }

    private sealed class ClassFactory(PrayerWidgetProvider provider) : IClassFactory
    {
        public int CreateInstance(IntPtr outer, ref Guid interfaceId, out IntPtr instance)
        {
            instance = IntPtr.Zero;
            if (outer != IntPtr.Zero) return unchecked((int)0x80040110); // CLASS_E_NOAGGREGATION
            var unknown = MarshalInspectable<IWidgetProvider>.FromManaged(provider);
            var result = Marshal.QueryInterface(unknown, in interfaceId, out instance);
            Marshal.Release(unknown);
            return result;
        }

        public int LockServer(bool locked) => 0;
    }
}

internal sealed class PrayerWidgetProvider : IWidgetProvider
{
    private readonly Dictionary<string, WidgetSize> _widgets = [];
    private readonly object _gate = new();

    public PrayerWidgetProvider()
    {
        // Widgets pinned in an earlier run.
        foreach (var info in WidgetManager.GetDefault().GetWidgetInfos() ?? [])
            _widgets[info.WidgetContext.Id] = info.WidgetContext.Size;
    }

    public void CreateWidget(WidgetContext context) => Track(context);

    public void Activate(WidgetContext context) => Track(context);

    public void OnWidgetContextChanged(WidgetContextChangedArgs args) => Track(args.WidgetContext);

    public void OnActionInvoked(WidgetActionInvokedArgs args) => Track(args.WidgetContext);

    public void Deactivate(string widgetId) { }

    public void DeleteWidget(string widgetId, string customState)
    {
        lock (_gate) _widgets.Remove(widgetId);
    }

    public void UpdateAll()
    {
        KeyValuePair<string, WidgetSize>[] widgets;
        lock (_gate) widgets = [.. _widgets];
        foreach (var (id, size) in widgets) Push(id, size);
    }

    private void Track(WidgetContext context)
    {
        lock (_gate) _widgets[context.Id] = context.Size;
        Push(context.Id, context.Size);
    }

    private static void Push(string id, WidgetSize size)
    {
        try
        {
            WidgetManager.GetDefault().UpdateWidget(new WidgetUpdateRequestOptions(id)
            {
                Template = Card(size),
                Data = "{}",
            });
        }
        catch (Exception e)
        {
            Log.Write(e);
        }
    }

    // The card is rendered with its values inlined, as an Adaptive Card.
    private static string Card(WidgetSize size)
    {
        var settings = AppState.Settings;
        var text = AppState.Text;
        var now = DateTimeOffset.Now;
        if (!settings.HasLocation)
        {
            var prompt = new[] { Block(text["ChooseLocation"]) };
            return JsonSerializer.Serialize(new { type = "AdaptiveCard", version = "1.5", body = prompt });
        }

        var next = Schedule.Next(settings, now);
        var body = new List<object>
        {
            Block(settings.CityName, subtle: true),
        };

        if (next is null)
        {
            body.Add(Block(text["NoPrayer"]));
        }
        else
        {
            body.Add(Block($"{text.Name(next.Prayer)}  {text.Time(next.Time, settings.Use24Hour)}",
                size: "large", weight: "bolder"));
            body.Add(Block(string.Format(text["Remaining"], text.Countdown(next.Time - now)), subtle: true));
        }

        if (size != WidgetSize.Small)
        {
            var times = Schedule.ForDay(settings, Schedule.Today(settings, now))
                .Where(t => size == WidgetSize.Large || Schedule.Announced.Contains(t.Prayer));
            foreach (var time in times)
            {
                var weight = next is not null && next.Time == time.Time ? "bolder" : "default";
                var name = Column("stretch", Block(text.Name(time.Prayer), weight: weight));
                var value = Column("auto", Block(text.Time(time.Time, settings.Use24Hour), weight: weight));
                body.Add(new
                {
                    type = "ColumnSet",
                    spacing = "small",
                    columns = text.IsRightToLeft ? new[] { value, name } : [name, value],
                });
            }
        }

        return JsonSerializer.Serialize(new { type = "AdaptiveCard", version = "1.5", body });
    }

    private static object Block(string value, string size = "default", string weight = "default", bool subtle = false) =>
        new
        {
            type = "TextBlock",
            text = value,
            wrap = true,
            size,
            weight,
            isSubtle = subtle,
            spacing = "small",
            horizontalAlignment = AppState.Text.IsRightToLeft ? "right" : "left",
        };

    private static object Column(string width, object item) =>
        new { type = "Column", width, items = new[] { item } };
}
