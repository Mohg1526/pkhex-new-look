using PKHeX.Core;

namespace ShowdownPlus;

/// <summary>Shared fonts, colors and small building blocks so every window looks the same.</summary>
internal static class Ui
{
    public static readonly Font Body = new("Segoe UI", 10f);
    public static readonly Font Bold = new("Segoe UI", 10f, FontStyle.Bold);
    public static readonly Font Heading = new("Segoe UI", 15f, FontStyle.Bold);
    public static readonly Font Big = new("Segoe UI", 12f, FontStyle.Bold);
    public static readonly Font Small = new("Segoe UI", 9f);

    public static bool Dark => Application.IsDarkModeEnabled;
    public static Color Warning => Dark ? Color.Orange : Color.FromArgb(190, 80, 0);
    public static Color Hint => Dark ? Color.Silver : Color.DimGray;
    public static Color Good => Dark ? Color.LightGreen : Color.FromArgb(0, 120, 40);

    public static Label Text(string text, Font? font = null, Color? color = null, int maxWidth = 0)
    {
        var label = new Label { Text = text, AutoSize = true, Font = font ?? Body, Margin = new Padding(0, 2, 0, 2) };
        if (color is { } c)
            label.ForeColor = c;
        if (maxWidth > 0)
            label.MaximumSize = new Size(maxWidth, 0);
        return label;
    }

    public static Button Button(string text, bool big = false)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            Font = big ? Big : Body,
            Padding = big ? new Padding(12, 6, 12, 6) : new Padding(6, 2, 6, 2),
            Margin = new Padding(0, 4, 8, 4),
        };
        return b;
    }

    public static ComboBox Dropdown(int width, bool typeToSearch = false)
    {
        var cb = new ComboBox
        {
            Width = width,
            Font = Body,
            DropDownStyle = typeToSearch ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
            MaxDropDownItems = 20,
            Margin = new Padding(0, 2, 8, 2),
        };
        if (typeToSearch)
        {
            cb.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            cb.AutoCompleteSource = AutoCompleteSource.ListItems;
        }
        return cb;
    }

    public static void SelectValue(ComboBox cb, int value)
    {
        var match = cb.Items.OfType<Choice>().FirstOrDefault(c => c.Value == value);
        if (match is not null)
            cb.SelectedItem = match;
        else if (cb.Items.Count != 0)
            cb.SelectedIndex = 0;
    }

    /// <summary>The value of the chosen item. For type-to-search boxes, also accepts typed text that matches an entry.</summary>
    public static int? SelectedValue(ComboBox cb)
    {
        if (cb.SelectedItem is Choice c)
            return c.Value;
        var typed = cb.Text.Trim();
        return cb.Items.OfType<Choice>().FirstOrDefault(x => string.Equals(x.Text, typed, StringComparison.OrdinalIgnoreCase))?.Value;
    }

    /// <summary>
    /// Runs slow work (like downloading a team link) off the window's thread, then hands the result back to the window.
    /// </summary>
    public static void RunInBackground<T>(Control owner, Func<T> work, Action<T> done, Action<Exception> failed)
    {
        Task.Run(() =>
        {
            T result;
            try { result = work(); }
            catch (Exception ex)
            {
                if (!owner.IsDisposed)
                    owner.BeginInvoke(() => failed(ex));
                return;
            }
            if (!owner.IsDisposed)
                owner.BeginInvoke(() => done(result));
        });
    }

    /// <summary>
    /// A warning shown when PKHeX has a blank save open (no game save loaded), since that can't be saved back to a game.
    /// </summary>
    public static Label? BlankSaveWarning(SaveFile sav, int maxWidth = 620) => sav.State.Exportable
        ? null
        : Text("⚠ PKHeX has a blank save open, not your game's save, so this can't be saved to your game. " +
               "To add Pokémon to your game, close this, open your save with File > Open, then try again.", Small, Warning, maxWidth);

    public static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), FlowDirection = FlowDirection.LeftToRight };
        row.Controls.AddRange(controls);
        return row;
    }

    public static FlowLayoutPanel Column(params Control[] controls)
    {
        var col = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), FlowDirection = FlowDirection.TopDown };
        col.Controls.AddRange(controls);
        return col;
    }
}

/// <summary>
/// A card showing one Pokémon: picture, name, item, ability, nature, moves, and any warnings in plain words.
/// </summary>
internal sealed class PokemonCard : Panel
{
    public PokemonCard(SetImportResult result, int width = 300)
    {
        BorderStyle = BorderStyle.FixedSingle;
        Width = width;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(8);
        Margin = new Padding(0, 0, 10, 10);
        MinimumSize = new Size(width, 0);
        MaximumSize = new Size(width, 0);

        var textWidth = width - 100;
        var pk = result.Entity;
        var picture = new PictureBox
        {
            Size = new Size(80, 64),
            SizeMode = PictureBoxSizeMode.Zoom,
            Margin = new Padding(0, 0, 8, 0),
            Image = pk is null ? null : TeamData.GetSprite(pk.Species, pk.Form, pk.IsShiny, pk.HeldItem, pk.Context),
        };
        picture.Visible = picture.Image is not null;
        if (!picture.Visible)
            textWidth = width - 20;
        var info = Ui.Column();
        info.Controls.Add(Ui.Text(result.Name, Ui.Big, maxWidth: textWidth));

        if (pk is null)
        {
            info.Controls.Add(Ui.Text("Can't be added", Ui.Bold, Ui.Warning));
        }
        else
        {
            var nature = pk.Format >= 8 ? pk.StatAlignment : pk.Nature;
            if (pk.HeldItem != 0)
                info.Controls.Add(Ui.Text("Holding: " + NewLook.ItemIds.Name(pk.HeldItem, pk.Context), maxWidth: textWidth));
            info.Controls.Add(Ui.Text("Ability: " + ShowdownImporter.AbilityName(pk.Ability), maxWidth: textWidth));
            info.Controls.Add(Ui.Text("Nature: " + TeamData.DescribeNature(nature), maxWidth: textWidth));
            var moves = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0).Select(m => TeamData.MoveName(m)).ToList();
            info.Controls.Add(Ui.Text("Moves: " + (moves.Count == 0 ? "none" : string.Join(", ", moves)), maxWidth: textWidth));
            if (pk.IsShiny)
                info.Controls.Add(Ui.Text("Shiny", Ui.Bold, Ui.Good));
        }

        foreach (var note in result.Notes)
            info.Controls.Add(Ui.Text((note.IsProblem ? "⚠ " : "✓ ") + note.Text, Ui.Small, note.IsProblem ? Ui.Warning : Ui.Good, textWidth));


        Controls.Add(Ui.Row(picture, info));
    }
}

/// <summary>
/// "Where should they go?" choice: the party, or the boxes starting at a chosen box.
/// </summary>
internal sealed class DestinationPicker : FlowLayoutPanel
{
    private readonly SaveFile SAV;
    private readonly RadioButton PartyOption = new() { AutoSize = true, Font = Ui.Body };
    private readonly RadioButton BoxOption = new() { AutoSize = true, Font = Ui.Body, Text = "In my boxes, starting at:" };
    private readonly ComboBox Boxes = Ui.Dropdown(260);
    private bool Refreshing;

    public DestinationPicker(SaveFile sav, int currentBox)
    {
        SAV = sav;
        AutoSize = true;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;

        Controls.Add(PartyOption);
        Controls.Add(Ui.Row(BoxOption, Boxes));
        Boxes.SelectedIndexChanged += (_, _) => { if (!Refreshing) BoxOption.Checked = true; };

        PartyOption.Visible = sav.HasParty;
        BoxOption.Visible = Boxes.Visible = sav.HasBox;
        RefreshCounts(currentBox);
        if (sav.HasBox)
            BoxOption.Checked = true;
        else
            PartyOption.Checked = true;
    }

    public ImportDestination Destination => PartyOption.Checked ? ImportDestination.Party : ImportDestination.Box;
    public int StartBox => Boxes.SelectedItem is Choice c ? c.Value : 0;
    public int FreeSpaces => Destination == ImportDestination.Party ? 6 - SAV.PartyCount : ShowdownImporter.FreeBoxSlotsFrom(SAV, StartBox);
    public string Describe() => Destination == ImportDestination.Party ? "your party" : $"your boxes (starting at {ShowdownImporter.BoxName(SAV, StartBox)})";

    public void RefreshCounts(int? box = null)
    {
        int keep = box ?? StartBox;
        if (SAV.HasParty)
        {
            int free = 6 - SAV.PartyCount;
            PartyOption.Text = free == 0 ? "In my party (it's full)" : $"In my party ({free} space{(free == 1 ? "" : "s")} free)";
            PartyOption.Enabled = free > 0;
            if (free == 0 && PartyOption.Checked && SAV.HasBox)
                BoxOption.Checked = true;
        }
        if (!SAV.HasBox)
            return;

        Refreshing = true;
        Boxes.BeginUpdate();
        Boxes.Items.Clear();
        for (int b = 0; b < SAV.BoxCount; b++)
        {
            int free = 0;
            for (int s = 0; s < SAV.BoxSlotCount; s++)
            {
                if (!SAV.IsBoxSlotOverwriteProtected(b, s) && SAV.GetBoxSlotAtIndex(b, s).Species == 0)
                    free++;
            }
            Boxes.Items.Add(new Choice($"{ShowdownImporter.BoxName(SAV, b)} ({free} free)", b));
        }
        Boxes.EndUpdate();
        Ui.SelectValue(Boxes, keep);
        Refreshing = false;
    }
}
