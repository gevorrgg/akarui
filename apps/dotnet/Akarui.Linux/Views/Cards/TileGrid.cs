using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Cards;

/// <summary>
/// Kana have named rows; the longer kanji and search lists reuse tiles as they scroll.
/// Each grid keeps its own cards, so one can slide out while another slides in.
/// </summary>
public sealed class TileGrid
{
    internal const int TileSize = 72;
    internal const int Gap = 8;

    private readonly Gtk.StringList symbols = Gtk.StringList.New(null);
    private readonly Dictionary<string, CharacterTile> tilesBySymbol = [];
    private readonly Gtk.GridView grid;
    private Adw.Clamp? kana;
    private int availableWidth;
    private readonly Theme theme;
    private readonly Func<string, Task> openCharacter;
    private readonly Action<Gtk.Widget, Func<string>>? attachPeek;

    /// <param name="attachPeek">Lets a tile be held for a look at its character.</param>
    public TileGrid(Theme theme, Func<string, Task> openCharacter, Action<Gtk.Widget, Func<string>>? attachPeek = null)
    {
        this.theme = theme;
        this.openCharacter = openCharacter;
        this.attachPeek = attachPeek;
        grid = Gtk.GridView.New(Gtk.NoSelection.New(symbols), CreateTileFactory());
        grid.SetMaxColumns(20);
        // Both charts use the same focusable, clickable tile; GridView only recycles it.
        grid.SetTooltipText("Characters");

        Scroller = Gtk.ScrolledWindow.New();
        Scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.External);
        Scroller.SetVexpand(true);
    }

    public Gtk.ScrolledWindow Scroller { get; }

    /// <summary>Keep spare width outside the grid rather than widening the gaps between kanji.</summary>
    public void Fit(int width)
    {
        if (width < TileSize)
        {
            return;
        }

        availableWidth = width;
        if (kana is not null)
        {
            KanaRows.Fit(kana, width);
            return;
        }

        var spare = width % (TileSize + Gap);
        grid.SetMarginStart(spare / 2);
        grid.SetMarginEnd(spare - spare / 2);
    }

    public void Show(BrowseState browse)
    {
        tilesBySymbol.Clear();

        foreach (var tile in browse.Tiles)
        {
            tilesBySymbol[tile.Symbol] = tile;
        }

        if (browse.KanaRows is { } rows)
        {
            kana = KanaRows.Create(rows, symbol => CreateKanaTile(tilesBySymbol[symbol]));
            Scroller.SetChild(kana);
        }
        else
        {
            kana = null;
            var newSymbols = browse.Tiles.Select(tile => tile.Symbol).ToArray();
            symbols.Splice(0, symbols.GetNItems(), newSymbols);

            if (grid.GetParent() is null)
            {
                Scroller.SetChild(grid);
            }
        }

        Fit(availableWidth);
        Scroller.GetVadjustment()?.SetValue(0);
    }

    private Gtk.Button CreateKanaTile(CharacterTile tile)
    {
        var button = CreateTile(() => tile.Symbol);
        FillTile(button, tile);

        return button;
    }

    private Gtk.SignalListItemFactory CreateTileFactory()
    {
        var factory = Gtk.SignalListItemFactory.New();
        factory.OnSetup += (_, args) => SetUpTile((Gtk.ListItem)args.Object);
        factory.OnBind += (_, args) => BindTile((Gtk.ListItem)args.Object);

        return factory;
    }

    private Gtk.Button CreateTile(Func<string> currentSymbol)
    {
        var symbol = Gtk.Label.New("");
        symbol.SetVexpand(true);
        var strength = Gtk.DrawingArea.New();
        strength.SetContentHeight(4);
        strength.SetMarginStart(12);
        strength.SetMarginEnd(12);

        var button = Gtk.Button.New();
        button.AddCssClass("surface");
        button.AddCssClass("card-tile");
        button.SetChild(Ui.Column(4, symbol, strength));
        button.OnClicked += async (_, _) =>
        {
            var selected = currentSymbol();
            if (selected.Length > 0)
            {
                await openCharacter(selected);
            }
        };
        attachPeek?.Invoke(button, currentSymbol);

        return button;
    }

    private void SetUpTile(Gtk.ListItem listItem)
    {
        // Recycled tiles always open the current item, not the one first bound to it.
        var tile = CreateTile(() => listItem.GetItem() is Gtk.StringObject shown ? shown.GetString() : "");
        tile.SetHalign(Gtk.Align.Center);
        tile.SetSizeRequest(TileSize, TileSize);
        tile.SetMarginTop(Gap / 2);
        tile.SetMarginBottom(Gap / 2);
        tile.SetMarginStart(Gap / 2);
        tile.SetMarginEnd(Gap / 2);
        listItem.SetChild(tile);
    }

    private void BindTile(Gtk.ListItem listItem)
    {
        var symbolText = ((Gtk.StringObject)listItem.GetItem()!).GetString();

        if (tilesBySymbol.TryGetValue(symbolText, out var tile))
        {
            FillTile((Gtk.Button)listItem.GetChild()!, tile);
        }
    }

    private void FillTile(Gtk.Button button, CharacterTile tile)
    {
        var box = (Gtk.Box)button.GetChild()!;
        var symbol = (Gtk.Label)box.GetFirstChild()!;
        var strength = (Gtk.DrawingArea)symbol.GetNextSibling()!;

        var fontSize = tile.Symbol.EnumerateRunes().Skip(1).Any() ? 24 : 34;
        symbol.SetMarkup(Ui.JapaneseMarkup(tile.Symbol, theme, fontSize));
        symbol.SetOpacity(tile.IsIntroduced ? 1 : 0.55);
        strength.SetDrawFunc((_, context, width, height) => DrawStrength(context, width, height, tile));
        button.SetTooltipText(DescribeTile(tile));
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
