using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using RedTime.App.Dialogs;
using RedTime.Core.Apps;
using RedTime.Core.Statistics;

namespace RedTime.App.Pages;

/// <summary>Une app qui peut entrer dans le groupe.</summary>
public sealed class MemberRow(TrackedApp app, Action<long, bool> set) : ObservableModel
{
    private bool _isMember;

    public long Id => app.Id;

    public string Name { get; private set; } = app.Name;

    public bool IsSoftware { get; private set; }

    public ImageSource? Image { get; private set; }

    public bool IsMember
    {
        get => _isMember;
        set => set(app.Id, value);
    }

    public void Update(TrackedApp current, bool isMember, ImageSource? image)
    {
        (Name, IsSoftware, Image, _isMember) = (current.Name, current.Kind == AppKind.Software, image, isMember);
        NotifyAll();
    }

    /// <summary>Lu par les lecteurs d'écran.</summary>
    public override string ToString() => Name;
}

/// <summary>Un groupe : son temps, son classement et ses apps.</summary>
public sealed class GroupPage(AppServices services, long groupId) : Page(services)
{
    private AppGroup? _group;
    private string _search = string.Empty;

    public override string Name => _group?.Name ?? string.Empty;

    public StatsModel Stats { get; } = new(services);

    public ObservableCollection<RankRow> Ranking { get; } = [];

    public ObservableCollection<MemberRow> Members { get; } = [];

    public bool HasData => Stats.HasData;

    public bool HasNoData => !HasData;

    public string EmptyText => _group?.AppIds.Count == 0 ? Strings.GroupNoApp : Strings.GroupNoTime;

    public bool AddsGames
    {
        get => _group?.AddsGames == true;
        set
        {
            Services.Groups.SetAddsGames(groupId, value);
            Services.NotifyChanged();
        }
    }

    public string Search
    {
        get => _search;
        set
        {
            _search = value;
            RefreshMembers();
        }
    }

    public override void Refresh()
    {
        _group = Services.Groups.All().FirstOrDefault(g => g.Id == groupId);
        if (_group is null)
        {
            Services.Navigator.GoBack();
            return;
        }

        Stats.Filter = new StatsFilter(_group.AppIds);
        Stats.Refresh();
        RankRow.Update(Ranking, Stats.Result!.Apps, Stats.Result.Total, Services);
        RefreshMembers();
        NotifyAll();
    }

    public void Rename()
    {
        var name = NameDialog.Ask(Strings.Rename, Strings.GroupName, Name, Strings.Save, wanted =>
            Services.Groups.Rename(groupId, wanted) ? null : Strings.GroupNameTaken);
        if (name is not null)
        {
            Services.NotifyChanged();
        }
    }

    public void Delete()
    {
        if (ConfirmDialog.Ask(Format.Text(Strings.GroupDeleteTitle, Name), Strings.GroupDeleteText, Strings.Delete))
        {
            Services.Groups.Delete(groupId);
            Services.NotifyChanged();
        }
    }

    protected override FrameworkElement CreateView() => new GroupView { DataContext = this };

    private void RefreshMembers()
    {
        var apps = Services.Apps.List(AppStatus.Tracked)
            .Where(a => LibraryPage.Contains(a.Name, _search.Trim()))
            .OrderBy(a => a.Name, StringComparer.Create(Format.Culture, ignoreCase: true))
            .ToList();
        Members.Sync(
            apps,
            r => r.Id,
            a => a.Id,
            a => new MemberRow(a, SetMember),
            (row, a) => row.Update(a, _group!.AppIds.Contains(a.Id), Services.Icons.Get(a.Id)));
    }

    private void SetMember(long appId, bool isMember)
    {
        Services.Groups.Set(groupId, appId, isMember);
        Services.NotifyChanged();
    }
}
