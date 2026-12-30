using Tmds.DBus.Protocol;

namespace RedTime.Agent;

internal enum TrayCommand
{
    Open = 1,
    Pause = 2,
    Quit = 4,
}

/// <summary>
/// Icône près de l'horloge, selon la norme commune à KDE et à la plupart des barres (StatusNotifierItem). C'est le
/// bureau qui dessine l'icône et son menu; GNOME ne le fait pas sans extension.
/// </summary>
/// <param name="chosen">Appelé sur un autre fil que celui de l'agent.</param>
internal sealed class Tray(DBusConnection bus, Action<TrayCommand> chosen)
{
    public const string IconName = "io.github.ouicmoijim.RedTime";

    private const string Watcher = "org.kde.StatusNotifierWatcher";
    private const string WatcherPath = "/StatusNotifierWatcher";
    private const string MenuPath = "/MenuBar";
    private const string ItemInterface = "org.kde.StatusNotifierItem";
    private const string MenuInterface = "com.canonical.dbusmenu";

    private volatile bool _isPaused;
    private uint _revision = 1;

    /// <summary>Une barre affiche l'icône en ce moment.</summary>
    public bool IsShown { get; private set; }

    /// <summary>Inscrit l'icône, et recommence quand la barre redémarre.</summary>
    public async Task ShowAsync(CancellationToken stop)
    {
        bus.AddMethodHandler(new Item(this));
        bus.AddMethodHandler(new Menu(this));
        using var watcher = await bus.WatchNameOwnerAsync(Watcher).ConfigureAwait(false);
        while (true)
        {
            var owner = await watcher.WaitForOwnerAsync(stop).ConfigureAwait(false);
            using var gone = CancellationTokenSource.CreateLinkedTokenSource(stop, watcher.GetOwnerChangedCancellationToken(owner));
            await bus.CallAsync(Watcher, WatcherPath, Watcher, "RegisterStatusNotifierItem", "s", (ref MessageWriter writer) => writer.WriteString(bus.UniqueName!))
                .ConfigureAwait(false);
            IsShown = true;
            await Task.Delay(Timeout.Infinite, gone.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            IsShown = false;
            stop.ThrowIfCancellationRequested();
        }
    }

    public void SetPaused(bool isPaused)
    {
        if (_isPaused == isPaused)
        {
            return;
        }

        _isPaused = isPaused;
        var revision = Interlocked.Increment(ref _revision);
        bus.Emit("/StatusNotifierItem", ItemInterface, "NewTitle");
        bus.Emit(MenuPath, MenuInterface, "LayoutUpdated", "ui", (ref MessageWriter writer) =>
        {
            writer.WriteUInt32(revision);
            writer.WriteInt32(0);
        });
    }

    private static void Finish(MethodContext context)
    {
        if (!context.NoReplyExpected)
        {
            context.Reply(context.CreateReplyWriter(null).CreateMessage());
        }
    }

    private static void ReplyProperties(MethodContext context, Dictionary<string, VariantValue> properties)
    {
        var reader = context.Request.GetBodyReader();
        _ = reader.ReadString();
        switch (context.Request.MemberAsString)
        {
            case "Get" when properties.TryGetValue(reader.ReadString(), out var value):
                var one = context.CreateReplyWriter("v");
                one.WriteVariant(value);
                context.Reply(one.CreateMessage());
                break;

            case "GetAll":
                var all = context.CreateReplyWriter("a{sv}");
                all.WriteDictionary(properties);
                context.Reply(all.CreateMessage());
                break;

            default:
                context.ReplyError("org.freedesktop.DBus.Error.UnknownProperty", "RedTime");
                break;
        }
    }

    private sealed class Item(Tray tray) : IPathMethodHandler
    {
        public string Path => "/StatusNotifierItem";

        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            if (context.IsPropertiesInterfaceRequest)
            {
                // Les images livrées avec le programme servent quand il n'est pas installé par un paquet.
                var icons = System.IO.Path.Combine(AppContext.BaseDirectory, "icons");
                ReplyProperties(context, new Dictionary<string, VariantValue>
                {
                    ["Category"] = VariantValue.String("ApplicationStatus"),
                    ["Id"] = VariantValue.String("redtime"),
                    ["Title"] = VariantValue.String(tray._isPaused ? Strings.PausedTip : Strings.AppName),
                    ["Status"] = VariantValue.String("Active"),
                    ["WindowId"] = VariantValue.Int32(0),
                    ["IconName"] = VariantValue.String(IconName),
                    ["IconThemePath"] = VariantValue.String(Directory.Exists(icons) ? icons : string.Empty),
                    ["ItemIsMenu"] = VariantValue.Bool(false),
                    ["Menu"] = VariantValue.ObjectPath(new ObjectPath(MenuPath)),
                });
                return default;
            }

            switch (context.Request.MemberAsString)
            {
                case "Activate" or "SecondaryActivate":
                    tray.Choose(TrayCommand.Open);
                    Finish(context);
                    break;

                // Le bureau montre lui-même le menu décrit plus bas.
                case "ContextMenu" or "Scroll" or "ProvideXdgActivationToken":
                    Finish(context);
                    break;

                default:
                    context.ReplyUnknownMethodError();
                    break;
            }

            return default;
        }
    }

    /// <summary>Menu de l'icône, décrit au bureau par la norme « dbusmenu ».</summary>
    private sealed class Menu(Tray tray) : IPathMethodHandler
    {
        private const string LayoutSignature = "(ia{sv}av)";
        private const int Separator = 3;

        private static readonly int[] s_items = [(int)TrayCommand.Open, (int)TrayCommand.Pause, Separator, (int)TrayCommand.Quit];

        public string Path => MenuPath;

        public bool HandlesChildPaths => false;

        public ValueTask HandleMethodAsync(MethodContext context)
        {
            if (context.IsPropertiesInterfaceRequest)
            {
                ReplyProperties(context, new Dictionary<string, VariantValue>
                {
                    ["Version"] = VariantValue.UInt32(3),
                    ["TextDirection"] = VariantValue.String("ltr"),
                    ["Status"] = VariantValue.String("normal"),
                    ["IconThemePath"] = VariantValue.Array(Array.Empty<string>()),
                });
                return default;
            }

            var reader = context.Request.GetBodyReader();
            switch (context.Request.MemberAsString)
            {
                case "GetLayout":
                    WriteLayout(context, reader.ReadInt32());
                    break;

                case "GetGroupProperties":
                    WriteProperties(context, reader.ReadArrayOfInt32());
                    break;

                case "GetProperty":
                    var item = PropertiesOf(reader.ReadInt32());
                    if (item.TryGetValue(reader.ReadString(), out var value))
                    {
                        var writer = context.CreateReplyWriter("v");
                        writer.WriteVariant(value);
                        context.Reply(writer.CreateMessage());
                    }
                    else
                    {
                        context.ReplyError("org.freedesktop.DBus.Error.InvalidArgs", "RedTime");
                    }

                    break;

                case "Event":
                    OnEvent(reader.ReadInt32(), reader.ReadString());
                    Finish(context);
                    break;

                case "EventGroup":
                    var end = reader.ReadArrayStart(DBusType.Struct);
                    while (reader.HasNext(end))
                    {
                        reader.AlignStruct();
                        OnEvent(reader.ReadInt32(), reader.ReadString());
                        _ = reader.ReadVariantValue();
                        _ = reader.ReadUInt32();
                    }

                    var unknown = context.CreateReplyWriter("ai");
                    unknown.WriteArray(Array.Empty<int>());
                    context.Reply(unknown.CreateMessage());
                    break;

                case "AboutToShow":
                    var ready = context.CreateReplyWriter("b");
                    ready.WriteBool(false);
                    context.Reply(ready.CreateMessage());
                    break;

                case "AboutToShowGroup":
                    var group = context.CreateReplyWriter("aiai");
                    group.WriteArray(Array.Empty<int>());
                    group.WriteArray(Array.Empty<int>());
                    context.Reply(group.CreateMessage());
                    break;

                default:
                    context.ReplyUnknownMethodError();
                    break;
            }

            return default;
        }

        private void OnEvent(int id, string name)
        {
            if (name == "clicked" && Enum.IsDefined((TrayCommand)id))
            {
                tray.Choose((TrayCommand)id);
            }
        }

        private Dictionary<string, VariantValue> PropertiesOf(int id) => id switch
        {
            0 => new() { ["children-display"] = VariantValue.String("submenu") },
            (int)TrayCommand.Open => Label(Strings.MenuOpen),
            (int)TrayCommand.Pause => Label(tray._isPaused ? Strings.MenuResume : Strings.MenuPause),
            Separator => new() { ["type"] = VariantValue.String("separator") },
            (int)TrayCommand.Quit => Label(Strings.MenuQuit),
            _ => [],
        };

        private static Dictionary<string, VariantValue> Label(string text) => new() { ["label"] = VariantValue.String(text) };

        private void WriteLayout(MethodContext context, int parent)
        {
            var writer = context.CreateReplyWriter("u" + LayoutSignature);
            writer.WriteUInt32(tray._revision);
            WriteItem(ref writer, parent, PropertiesOf(parent), parent == 0 ? s_items : []);
            context.Reply(writer.CreateMessage());
        }

        private void WriteItem(ref MessageWriter writer, int id, Dictionary<string, VariantValue> properties, int[] children)
        {
            writer.WriteStructureStart();
            writer.WriteInt32(id);
            writer.WriteDictionary(properties);
            var start = writer.WriteArrayStart(DBusType.Variant);
            foreach (var child in children)
            {
                // Une valeur de type libre s'écrit avec sa signature devant.
                writer.WriteSignature(LayoutSignature);
                WriteItem(ref writer, child, PropertiesOf(child), []);
            }

            writer.WriteArrayEnd(start);
        }

        private void WriteProperties(MethodContext context, int[] ids)
        {
            var writer = context.CreateReplyWriter("a(ia{sv})");
            var start = writer.WriteArrayStart(DBusType.Struct);
            foreach (var id in ids.Length > 0 ? ids : [0, .. s_items])
            {
                writer.WriteStructureStart();
                writer.WriteInt32(id);
                writer.WriteDictionary(PropertiesOf(id));
            }

            writer.WriteArrayEnd(start);
            context.Reply(writer.CreateMessage());
        }
    }

    private void Choose(TrayCommand command) => chosen(command);
}
