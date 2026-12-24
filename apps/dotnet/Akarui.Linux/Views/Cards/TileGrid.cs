using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Cards;

/// <summary>
/// One scrolling grid of character tiles. Only visible tiles are built, and tiles are reused
/// while scrolling. Each grid keeps its own cards, so one can slide out while another slides in.
/// </summary>
public sealed class TileGrid
{
    private const int TileSize = 72;

    private readonly Gtk.StringList symbols = Gtk.StringList.New(null);
    private readonly Dictionary<string, CharacterTile> tilesBySymbol = [];
    private readonly Gtk.GridView grid;
    private readonly Theme theme;
    private readonly Action<Gtk.Widget, Func<string>>? attachPeek;

    /// <param name="attachPeek">Lets a tile be held for a look at its character.</param>
    public TileGrid(Theme theme, Func<string, Task> openCharacter, Action<Gtk.Widget, Func<string>>? attachPeek = null)
    {
        this.theme = theme;
        this.attachPeek = attachPeek;
        grid = Gtk.GridView.New(Gtk.NoSelection.New(symbols), CreateTileFactory());
        grid.SetMaxColumns(20);
        grid.SetSingleClickActivate(true);
        grid.OnActivate += async (_, args) => await OpenTileAsync(args.Position, openCharacter);
        grid.SetTooltipText("Characters");

        Scroller = Gtk.ScrolledWindow.New();
        Scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.External);
        Scroller.SetChild(grid);
        Scroller.SetVexpand(true);
    }

    public Gtk.ScrolledWindow Scroller { get; }

    public void Show(IReadOnlyList<CharacterTile> tiles)
    {
        tilesBySymbol.Clear();

        foreach (var tile in tiles)
        {
            tilesBySymbol[tile.Symbol] = tile;
        }

        var newSymbols = tiles.Select(tile => tile.Symbol).ToArray();
        symbols.Splice(0, symbols.GetNItems(), newSymbols);
        Scroller.GetVadjustment()?.SetValue(0);
    }

    private Gtk.SignalListItemFactory CreateTileFactory()
    {
        var factory = Gtk.SignalListItemFactory.New();
        factory.OnSetup += (_, args) => SetUpTile((Gtk.ListItem)args.Object);
        factory.OnBind += (_, args) => BindTile((Gtk.ListItem)args.Object);

        return factory;
    }

    private void SetUpTile(Gtk.ListItem listItem)
    {
        var symbol = Gtk.Label.New("");
        var strength = Gtk.DrawingArea.New();
        strength.SetContentHeight(4);
        strength.SetMarginStart(12);
        strength.SetMarginEnd(12);

        var tile = Ui.Column(4, symbol, strength);
        tile.AddCssClass("surface");
        tile.AddCssClass("card-tile");
        tile.SetSizeRequest(TileSize, TileSize);
        tile.SetMarginTop(4);
        tile.SetMarginBottom(4);
        tile.SetMarginStart(4);
        tile.SetMarginEnd(4);
        symbol.SetVexpand(true);
        listItem.SetChild(tile);
        // The tile is reused while scrolling: the character is the one it shows when it is held.
        attachPeek?.Invoke(tile, () => listItem.GetItem() is Gtk.StringObject shown ? shown.GetString() : "");
    }

    private void BindTile(Gtk.ListItem listItem)
    {
        var symbolText = ((Gtk.StringObject)listItem.GetItem()!).GetString();
        var isKnownTile = tilesBySymbol.TryGetValue(symbolText, out var tile);

        if (!isKnownTile)
        {
            return;
        }

        var box = (Gtk.Box)listItem.GetChild()!;
        var symbol = (Gtk.Label)box.GetFirstChild()!;
        var strength = (Gtk.DrawingArea)symbol.GetNextSibling()!;

        symbol.SetMarkup(Ui.JapaneseMarkup(tile!.Symbol, theme, 34));
        symbol.SetOpacity(tile.IsIntroduced ? 1 : 0.55);
        strength.SetDrawFunc((_, context, width, height) => DrawStrength(context, width, height, tile));
        box.SetTooltipText(DescribeTile(tile));
    }

    private void DrawStrength(Cairo.Context context, int width, int height, CharacterTile tile)
    {
        if (!tile.IsIntroduced)
        {
            return;
        }

        var lineWidth = Math.Max(4, width * Math.Clamp(tile.Strength, 0, 1));
        theme.Good.Use(context);
        context.Rectangle(0, 0, lineWidth, height);
        context.Fill();
    }

    private async Task OpenTileAsync(uint position, Func<string, Task> openCharacter)
    {
        var symbol = symbols.GetString(position);

        if (symbol is not null)
        {
            await openCharacter(symbol);
        }
    }

    private static string DescribeTile(CharacterTile tile)
    {
        if (!tile.IsIntroduced)
        {
            return $"{tile.Symbol}, not studied yet";
        }

        var percentage = Math.Round(tile.Strength * 100);

        return $"{tile.Symbol}, {percentage}% strong";
    }
}
