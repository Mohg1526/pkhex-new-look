using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Teams: build up to six Pokémon, keep them as Showdown text files, paste teams from Showdown,
/// copy them back, and add a whole team to the game in one click.
/// </summary>
internal sealed class TeamsScreen : Screen
{
    private readonly Card teamsCard = new("My teams");
    private readonly RowList teamList = new();
    private readonly Pill newTeam, paste;
    private readonly FieldBox name = new("Team name");
    private readonly Pill copy, delete;
    private readonly TeamCard[] cards = new TeamCard[6];
    private readonly Label empty = W.L("", 17, 1, Theme.Muted, 520);
    private readonly Label noteLabel = W.L("", 13, 1, Theme.Warn);
    private readonly Pill toParty, toBoxes, boxPick, addToGame;
    private readonly List<PKM> members = [];
    private readonly List<string> problems = [];
    private string? current;
    private int startBox;
    private bool toPartyChosen;

    public override string Section => "teams";
    private string Folder => Path.Combine(Shell.Host.DataFolder, "Teams");

    public TeamsScreen(Shell shell) : base(shell)
    {
        newTeam = W.P("+ New team", PillKind.Light, (_, _) => NewTeam(), 15, 44);
        paste = W.P("Paste from Showdown", PillKind.Accent, (_, _) => PasteTeam(), 15, 44);
        teamList.Picked += row => { if (row.Tag is string file) Open(file); };
        teamList.EmptyText = "No teams yet.";
        teamsCard.Controls.AddRange([teamList, newTeam, paste]);
        teamsCard.Layout += (_, _) =>
        {
            var r = teamsCard.Inner;
            paste.SetBounds(r.X, r.Bottom - 44, r.Width, 44);
            newTeam.SetBounds(r.X, paste.Top - 10 - 44, r.Width, 44);
            teamList.SetBounds(r.X, r.Y, r.Width, newTeam.Top - 14 - r.Y);
        };

        name.Box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Rename(); } };
        name.Box.Leave += (_, _) => Rename();
        copy = W.P("Copy for Showdown", PillKind.Light, (_, _) => CopyTeam(), 14, 44);
        // Held down to work, so a team is never deleted by a stray click.
        delete = W.P("Hold to delete team", PillKind.Outline, null, 14, 44);
        delete.Hold = true;
        delete.HoldingText = "Keep holding…";
        delete.AccessibleName = "Delete team";
        delete.Click += (_, _) => DeleteTeamNow(confirmed: delete.Held);
        for (int i = 0; i < 6; i++)
        {
            int index = i;
            cards[i] = new TeamCard();
            cards[i].Click += (_, _) => CardClicked(index);
            cards[i].RemoveClicked += () => RemoveMember(index);
            Body.Controls.Add(cards[i]);
        }
        Body.Controls.AddRange([teamsCard, name, copy, delete, empty, noteLabel]);

        Footer.AddLeft(W.L("Put this team in:", 15, 1, Theme.Muted)).Margin = new Padding(0, 12, 10, 0);
        toParty = Footer.AddLeft(W.P("My party", PillKind.Dark, (_, _) => SetDestination(true), 14, 40));
        toBoxes = Footer.AddLeft(W.P("My boxes", PillKind.Dark, (_, _) => SetDestination(false), 14, 40));
        boxPick = Footer.AddLeft(W.P("starting at Box 1  ▾", PillKind.Link, (_, _) => BoxMenu(), 14, 40));
        addToGame = Footer.AddRight(W.P("Add team to my game", PillKind.Accent, (_, _) => AddToGame(), 16));
        SetDestination(false);
    }

    public override void OnShown()
    {
        Directory.CreateDirectory(Folder);
        ListTeams();
        if (current is not null && File.Exists(current))
            Open(current, keep: true);
        else if (teamList.Selected is null && Files().FirstOrDefault() is { } first)
            Open(first);
        else
            ShowTeam();
    }

    private IEnumerable<string> Files() => Directory.Exists(Folder)
        ? Directory.EnumerateFiles(Folder, "*.txt").OrderByDescending(File.GetLastWriteTimeUtc)
        : [];

    private void ListTeams()
    {
        var rows = new List<ListRow>();
        foreach (var file in Files())
        {
            int count = 0;
            try { count = ShowdownImporter.ParseTeam(File.ReadAllText(file), out _).Count; }
            catch { }
            rows.Add(new ListRow { Title = Path.GetFileNameWithoutExtension(file), Sub = count == 1 ? "1 Pokémon" : $"{count} Pokémon", Tag = file });
        }
        teamList.SetRows(rows, r => r.Tag as string == current, keepScroll: true);
    }

    private void Open(string file, bool keep = false)
    {
        if (!keep && file == current)
            return;
        current = file;
        members.Clear();
        problems.Clear();
        string text;
        try { text = File.ReadAllText(file); }
        catch (Exception ex)
        {
            Shell.Say($"Couldn't open that team: {ex.Message}");
            return;
        }
        foreach (var set in ShowdownImporter.ParseTeam(text, out _).Take(6))
        {
            var notes = new List<ImportNote>();
            var pk = ShowdownImporter.Build(SAV, set, Shell.Host.HaX, notes, includeParseErrors: false, Shell.Host.Language);
            if (pk is null)
                problems.AddRange(notes.Where(n => n.IsProblem).Select(n => n.Text));
            else
                members.Add(pk);
        }
        teamList.Select(r => r.Tag as string == file);
        ShowTeam();
    }

    private void ShowTeam()
    {
        bool has = current is not null;
        name.Visible = copy.Visible = delete.Visible = has;
        foreach (var c in cards)
            c.Visible = has;
        empty.Visible = !has;
        empty.Text = "No teams yet.\n\nClick \"+ New team\" to build one, or copy a team in Pokémon Showdown (Teambuilder → Import/Export) and click \"Paste from Showdown\".";
        if (has)
        {
            name.Box.Text = Path.GetFileNameWithoutExtension(current!);
            for (int i = 0; i < 6; i++)
                cards[i].Set(i < members.Count ? members[i] : null, i == members.Count);
        }
        noteLabel.Text = problems.Count == 0 ? "" : "⚠ " + string.Join("  ·  ", problems.Take(3));
        noteLabel.Visible = problems.Count != 0;
        copy.Enabled = members.Count != 0;
        addToGame.Enabled = members.Count != 0 && Shell.HasRealSave;
        addToGame.Text = Shell.HasRealSave ? "Add team to my game" : "Open a save to add teams";
        addToGame.Fit();
        toParty.Visible = SAV.HasParty;
        toBoxes.Visible = boxPick.Visible = SAV.HasBox;
        if (!SAV.HasParty && toPartyChosen)
            SetDestination(false);
        Footer.PerformLayout();
        Body.PerformLayout();
        Invalidate(true);
    }

    protected override void LayoutBody()
    {
        var a = Area;
        teamsCard.SetBounds(a.X, a.Y, 270, a.Height);
        int x = teamsCard.Right + 24, w = a.Right - x;
        delete.Location = new Point(a.Right - delete.Width, a.Y + 7);
        copy.Location = new Point(delete.Left - 10 - copy.Width, a.Y + 7);
        name.SetBounds(x, a.Y, Math.Max(160, Math.Min(440, copy.Left - 20 - x)), 58);
        int top = a.Y + 74;
        noteLabel.MaximumSize = new Size(w, 0);
        noteLabel.Location = new Point(x, top);
        if (noteLabel.Visible)
            top = noteLabel.Bottom + 10;
        int gap = 16;
        int cw = (w - gap * 2) / 3, ch = Math.Min(250, (a.Bottom - top - gap) / 2);
        for (int i = 0; i < 6; i++)
            cards[i].SetBounds(x + i % 3 * (cw + gap), top + i / 3 * (ch + gap), cw, ch);
        empty.MaximumSize = new Size(Math.Min(560, w), 0);
        empty.Location = new Point(x, a.Y + 10);
    }

    private void SetDestination(bool party)
    {
        toPartyChosen = party && SAV.HasParty;
        toParty.Selected = toPartyChosen;
        toBoxes.Selected = !toPartyChosen;
        boxPick.Visible = !toPartyChosen && SAV.HasBox;
        startBox = Math.Clamp(startBox, 0, Math.Max(0, SAV.BoxCount - 1));
        boxPick.Text = $"starting at {ShowdownImporter.BoxName(SAV, startBox)}  ▾";
        boxPick.Fit();
        Footer.PerformLayout();
    }

    private void BoxMenu()
    {
        var menu = new ContextMenuStrip { Font = Theme.F(14, 0) };
        for (int b = 0; b < SAV.BoxCount; b++)
        {
            int target = b;
            int free = 0;
            for (int s = 0; s < SAV.BoxSlotCount; s++)
                if (SAV.GetBoxSlotAtIndex(b, s).Species == 0 && !SAV.IsBoxSlotOverwriteProtected(b, s))
                    free++;
            var item = (ToolStripMenuItem)menu.Items.Add($"{ShowdownImporter.BoxName(SAV, b)}   ({free} empty)");
            item.Checked = b == startBox;
            item.Click += (_, _) => { startBox = target; SetDestination(false); };
        }
        menu.Show(boxPick, new Point(0, boxPick.Height));
    }

    private void CardClicked(int index)
    {
        if (current is null)
            return;
        if (index < members.Count)
        {
            Shell.Go(new EditorScreen(Shell, members[index], "the team", edited =>
            {
                members[index] = edited;
                return SaveTeam();
            }, section: "teams"));
            return;
        }
        if (members.Count >= 6)
            return;
        Shell.Go(new SpeciesPickerScreen(Shell, "Add a Pokémon to the team", (species, form) =>
        {
            var pk = NewMon.Make(Shell, species, form);
            if (pk is null)
                return;
            Shell.Back();
            Shell.Go(new EditorScreen(Shell, pk, "the team", edited =>
            {
                if (members.Count >= 6)
                    return "This team already has six Pokémon.";
                members.Add(edited);
                return SaveTeam();
            }, isNew: true, section: "teams"));
        }, "teams"));
    }

    private void RemoveMember(int index)
    {
        if (index >= members.Count)
            return;
        var who = ShowdownImporter.SpeciesName(members[index].Species);
        if (!Shell.Ask($"Take {who} off this team?"))
            return;
        members.RemoveAt(index);
        SaveTeam();
        ShowTeam();
        ListTeams();
    }

    private string TeamText() => members.Count == 0 ? "" : ShowdownParsing.GetShowdownSets(members, Environment.NewLine + Environment.NewLine);

    private string? SaveTeam()
    {
        if (current is null)
            return "No team is open.";
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(current, TeamText());
        }
        catch (Exception ex)
        {
            return $"Couldn't save the team: {ex.Message}";
        }
        return null;
    }

    private string UniqueFile(string wanted)
    {
        var clean = string.Concat(wanted.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c)).Trim();
        if (clean.Length == 0)
            clean = "My team";
        if (clean.Length > 60)
            clean = clean[..60].Trim();
        var path = Path.Combine(Folder, clean + ".txt");
        for (int n = 2; File.Exists(path) && !string.Equals(path, current, StringComparison.OrdinalIgnoreCase); n++)
            path = Path.Combine(Folder, $"{clean} {n}.txt");
        return path;
    }

    private void NewTeam()
    {
        Directory.CreateDirectory(Folder);
        var file = UniqueFile("New team");
        File.WriteAllText(file, "");
        current = null;
        Open(file);
        ListTeams();
        name.Box.Focus();
        name.Box.SelectAll();
    }

    private void PasteTeam()
    {
        paste.ProgressText = "Reading your team…";
        paste.Progress = 0.5f;
        paste.Refresh();
        try { PasteTeamNow(); }
        finally { paste.Progress = null; }
    }

    private void PasteTeamNow()
    {
        var text = Clipboard.ContainsText() ? Clipboard.GetText() : "";
        var sets = ShowdownImporter.ParseTeam(text, out _);
        if (sets.Count == 0)
        {
            Shell.Say("There's no Showdown team copied right now.\n\nIn Pokémon Showdown, open the Teambuilder, pick your team, click \"Import/Export\", copy all the text, then click \"Paste from Showdown\" again.", "Paste from Showdown");
            return;
        }
        Directory.CreateDirectory(Folder);
        var firstLine = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("===", StringComparison.Ordinal));
        var title = firstLine is null ? "Pasted team" : firstLine.Trim('=', ' ').Split(']').Last().Trim();
        var file = UniqueFile(title.Length == 0 ? "Pasted team" : title);
        current = null;
        File.WriteAllText(file, string.Join(Environment.NewLine + Environment.NewLine, sets.Take(6).Select(s => s.Text)));
        Open(file);
        if (members.Count != 0)
            SaveTeam(); // rewrite it in this game's terms, so it opens the same next time
        ListTeams();
        if (sets.Count > 6)
            Shell.Say($"That paste had {sets.Count} Pokémon. A team holds six, so the first six were kept.");
    }

    private void Rename()
    {
        if (current is null)
            return;
        var wanted = name.Box.Text.Trim();
        if (wanted.Length == 0 || wanted == Path.GetFileNameWithoutExtension(current))
        {
            name.Box.Text = Path.GetFileNameWithoutExtension(current);
            return;
        }
        var file = UniqueFile(wanted);
        try
        {
            File.Move(current, file);
            current = file;
        }
        catch (Exception ex)
        {
            Shell.Say($"Couldn't rename the team: {ex.Message}");
        }
        name.Box.Text = Path.GetFileNameWithoutExtension(current);
        ListTeams();
    }

    private void CopyTeam()
    {
        if (members.Count == 0)
            return;
        Clipboard.SetText(TeamText());
        Shell.Say("Copied! In Pokémon Showdown, open the Teambuilder, click \"New Team\", then \"Import from text\", and paste.", "Copy for Showdown");
    }

    private void DeleteTeam() => DeleteTeamNow(confirmed: false);

    private void DeleteTeamNow(bool confirmed)
    {
        if (current is null)
            return;
        if (!confirmed && !Shell.Ask($"Delete the team \"{Path.GetFileNameWithoutExtension(current)}\"? This can't be undone."))
            return;
        try { File.Delete(current); }
        catch (Exception ex)
        {
            Shell.Say($"Couldn't delete the team: {ex.Message}");
            return;
        }
        current = null;
        members.Clear();
        ListTeams();
        if (Files().FirstOrDefault() is { } next)
            Open(next);
        else
            ShowTeam();
    }

    private void AddToGame()
    {
        if (members.Count == 0 || !Shell.HasRealSave)
            return;
        var dest = toPartyChosen ? ImportDestination.Party : ImportDestination.Box;
        if (dest == ImportDestination.Party && SAV.PartyCount + members.Count > 6)
        {
            int room = 6 - SAV.PartyCount;
            if (!Shell.Ask($"Your party only has room for {room}. Put the team in your boxes instead?"))
                return;
            dest = ImportDestination.Box;
        }
        if (dest == ImportDestination.Box && ShowdownImporter.FreeBoxSlotsFrom(SAV, startBox) < members.Count)
        {
            Shell.Say("There aren't enough empty box spaces from that box on. Pick an earlier box, or free up some space.");
            return;
        }
        // The button turns into a progress bar while each Pokémon is checked and made legal (a second or two).
        var text = addToGame.Text;
        List<SetImportResult> results;
        try
        {
            results = ShowdownImporter.ImportEntities(SAV, members, dest, startBox, (i, n) =>
            {
                addToGame.ProgressText = $"Adding {i + 1} of {n}…";
                addToGame.Progress = (i + 0.35f) / n;
                addToGame.Refresh();
            });
            addToGame.ProgressText = "Done!";
            addToGame.Progress = 1;
            addToGame.Refresh();
        }
        finally
        {
            addToGame.Progress = null;
            addToGame.Text = text;
        }
        Shell.SaveChanged();
        int added = results.Count(r => r.Imported);
        var where = results.Where(r => r.Imported).Select(r => r.Location).FirstOrDefault() ?? "";
        var lines = results.Where(r => !r.Imported).Select(r => $"• {r.Name}: {string.Join(" ", r.Notes.Select(n => n.Text))}").ToList();
        var message = added == 0 ? "Nothing was added." : $"Added {added} Pokémon" + (dest == ImportDestination.Party ? " to your party." : $", starting at {where}.");
        if (lines.Count != 0)
            message += "\n\n" + string.Join("\n", lines);
        message += "\n\nClick \"Save to my game\" at the top when you're ready to keep the changes.";
        Shell.Say(message, "Add team to my game");
    }
}

/// <summary>One Pokémon on a team, or the "add a Pokémon" space.</summary>
internal sealed class TeamCard : Drawn
{
    private PKM? pk;
    private bool addSpace;
    public event Action? RemoveClicked;

    protected override bool IsButton => pk is not null || addSpace;
    protected override string SpokenText => pk is null ? (addSpace ? "Add a Pokémon" : "") : ShowdownImporter.SpeciesName(pk.Species);

    public TeamCard()
    {
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public void Set(PKM? mon, bool isAddSpace)
    {
        pk = mon;
        addSpace = isAddSpace;
        Visible = true;
        Invalidate();
    }

    private RectangleF RemoveBox => new(Width - 38, 8, 30, 30);

    protected override void OnClick(EventArgs e)
    {
        if (pk is not null && RemoveBox.Contains(PointToClient(MousePosition)))
        {
            RemoveClicked?.Invoke();
            return;
        }
        if (pk is not null || addSpace)
            base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space && (pk is not null || addSpace))
            base.OnClick(EventArgs.Empty);
        else if (e.KeyCode == Keys.Delete && pk is not null)
            RemoveClicked?.Invoke();
        base.OnKeyDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        if (pk is null)
        {
            Cursor = addSpace ? Cursors.Hand : Cursors.Default;
            if (!addSpace)
            {
                Theme.Fill(g, r, 16, Color.FromArgb(70, Theme.EmptyTile));
                return;
            }
            Theme.Fill(g, r, 16, Hover ? Theme.Row : Theme.EmptyTile);
            using (var pen = new Pen(Theme.PanelEdge, 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            using (var path = Theme.Round(RectangleF.Inflate(r, -5, -5), 12))
                g.DrawPath(pen, path);
            Theme.Text(g, "+", Theme.F(40, 1), Color.White, new RectangleF(r.X, r.Y, r.Width, r.Height / 2 + 10), StringAlignment.Center, StringAlignment.Far);
            Theme.Text(g, "Add a Pokémon", Theme.F(16, 1), Theme.Muted, new RectangleF(r.X, r.Y + r.Height / 2 + 12, r.Width, 30), StringAlignment.Center, StringAlignment.Near);
            return;
        }

        Theme.Fill(g, r, 16, Theme.Panel);
        Theme.Stroke(g, r, 16, Hover || Focused ? Theme.Accent : Theme.PanelEdge, 2);
        var sprite = Sprites.Pokemon(pk);
        Theme.SpriteFit(g, sprite, new RectangleF(10, 8, 96, 80), 2);
        var species = ShowdownImporter.SpeciesName(pk.Species);
        var title = pk.IsNicknamed ? pk.Nickname : species;
        Theme.Text(g, title, Theme.F(18, 2), Color.White, new RectangleF(110, 14, r.Width - 150, 28), StringAlignment.Near, StringAlignment.Near);
        Theme.Text(g, $"Lv. {pk.CurrentLevel}" + (pk.IsShiny ? " · ★ Shiny" : ""), Theme.F(13, 1), Theme.Muted, new RectangleF(110, 42, r.Width - 120, 20), StringAlignment.Near, StringAlignment.Near);
        var item = pk.HeldItem == 0 ? "No item" : ItemIds.Name(pk.HeldItem, pk.Context);
        var icon = Sprites.Item(ItemIds.Modern(pk.HeldItem, pk.Context), pk.Context);
        float ix = 110;
        if (icon is not null)
        {
            Theme.Sprite(g, icon, new RectangleF(ix - 4, 60, icon.Width, icon.Height));
            ix += icon.Width;
        }
        Theme.Text(g, item, Theme.F(13, 1), Color.White, new RectangleF(ix, 62, r.Right - ix - 10, 22), StringAlignment.Near, StringAlignment.Near);

        // Remove button
        var rb = RemoveBox;
        bool overRemove = Hover && rb.Contains(PointToClient(MousePosition));
        Theme.Fill(g, rb, 15, overRemove ? Theme.WarnInk : Theme.Deep);
        using (var pen = new Pen(Color.White, 2.2f))
        {
            float c = 6;
            g.DrawLine(pen, rb.X + c + 3, rb.Y + c + 3, rb.Right - c - 3, rb.Bottom - c - 3);
            g.DrawLine(pen, rb.Right - c - 3, rb.Y + c + 3, rb.X + c + 3, rb.Bottom - c - 3);
        }

        float y = 96;
        if (pk.Format >= 3 && y + 22 < r.Bottom)
        {
            Theme.Text(g, ShowdownImporter.AbilityName(pk.Ability), Theme.F(13, 1), Theme.Muted, new RectangleF(14, y, r.Width - 28, 20), StringAlignment.Near, StringAlignment.Near);
            y += 26;
        }
        float mw = (r.Width - 28 - 6) / 2;
        for (int i = 0; i < 4; i++)
        {
            var mv = pk.GetMove(i);
            var mr = new RectangleF(14 + i % 2 * (mw + 6), y + i / 2 * 32, mw, 26);
            if (mr.Bottom > r.Bottom - 6)
                break;
            if (mv == 0)
            {
                Theme.Fill(g, mr, 8, Theme.EmptyTile);
                continue;
            }
            Theme.Fill(g, mr, 8, Theme.TypeColor(MoveInfo.GetType(mv, pk.Context)));
            Theme.Text(g, TeamData.MoveName(mv), Theme.F(12.5f, 1), Color.White, RectangleF.Inflate(mr, -6, 0), StringAlignment.Center);
        }
    }
}
