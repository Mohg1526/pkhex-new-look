using PKHeX.Core;

namespace ShowdownPlus;

/// <summary>
/// Build a team of up to 6 with dropdowns instead of Showdown text, then add it to the game
/// or copy it for Pokémon Showdown.
/// </summary>
public sealed class TeamBuilderForm : Form
{
    private const int TeamSize = 6;

    private readonly SaveFile SAV;
    private readonly bool HaX;
    private readonly string Language;
    private readonly Action? ExportSave;
    private readonly TeamData Data;

    private readonly TeamMember?[] Team = new TeamMember?[TeamSize];
    private int Current;
    private bool Loading;
    private bool Unsaved;

    /// <summary>True once at least one Pokémon was written to the save.</summary>
    public bool ImportedAny { get; private set; }

    // Left side
    private readonly Button[] SlotButtons = new Button[TeamSize];

    // Editor
    private readonly FlowLayoutPanel Editor = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12, 0, 12, 12) };
    private readonly Label EditorTitle = Ui.Text(string.Empty, Ui.Heading);
    private readonly Button RemoveButton = Ui.Button("Remove this Pokémon");
    private readonly ComboBox SpeciesBox = Ui.Dropdown(260, typeToSearch: true);
    private readonly ComboBox FormBox = Ui.Dropdown(200);
    private readonly TextBox NicknameBox = new() { Width = 160, Font = Ui.Body, MaxLength = 12, Margin = new Padding(0, 2, 8, 2) };
    private readonly NumericUpDown LevelBox = new() { Minimum = 1, Maximum = 100, Value = 100, Width = 70, Font = Ui.Body };
    private readonly CheckBox ShinyBox = new() { Text = "Shiny", AutoSize = true, Font = Ui.Body, Margin = new Padding(12, 4, 0, 0) };
    private readonly ComboBox AbilityBox = Ui.Dropdown(260);
    private readonly CheckBox AllAbilitiesBox = new() { Text = "Show every ability (HaX)", AutoSize = true, Font = Ui.Small };
    private readonly ComboBox ItemBox = Ui.Dropdown(260, typeToSearch: true);
    private readonly ComboBox NatureBox = Ui.Dropdown(330);
    private readonly ComboBox[] MoveBoxes = [Ui.Dropdown(220, true), Ui.Dropdown(220, true), Ui.Dropdown(220, true), Ui.Dropdown(220, true)];
    private readonly CheckBox AllMovesBox = new() { Text = "Also show moves it can't normally learn", AutoSize = true, Font = Ui.Small };
    private readonly Button SuggestMovesButton = Ui.Button("Pick moves for me");
    private readonly ComboBox TrainingBox = Ui.Dropdown(330);
    private readonly Label TrainingHint = Ui.Text(string.Empty, Ui.Small, Ui.Hint, 520);
    private readonly NumericUpDown[] EvBoxes = new NumericUpDown[6];
    private readonly Label EvTotal = Ui.Text(string.Empty, Ui.Small);
    private readonly FlowLayoutPanel CustomEvs = Ui.Row();
    private readonly ComboBox TeraBox = Ui.Dropdown(220);
    private readonly List<Control> DetailSections = [];
    private Control FormRow = null!;

    // Bottom
    private readonly DestinationPicker Picker;

    // Showdown order on screen, PKHeX order in the data.
    private static readonly (string Name, int Index)[] EvOrder =
        [("HP", TeamMember.HP), ("Atk", TeamMember.Atk), ("Def", TeamMember.Def), ("Sp.Atk", TeamMember.SpA), ("Sp.Def", TeamMember.SpD), ("Speed", TeamMember.Spe)];

    public TeamBuilderForm(SaveFile sav, bool hax, string language, int currentBox, Action? exportSave, IEnumerable<TeamMember>? start = null)
    {
        SAV = sav;
        HaX = hax;
        Language = language;
        ExportSave = exportSave;
        Data = new TeamData(sav, hax);
        Picker = new DestinationPicker(sav, currentBox);

        if (start is not null)
        {
            int i = 0;
            foreach (var m in start.Take(TeamSize))
                Team[i++] = m;
            Unsaved = i != 0;
        }

        Text = "Team Builder" + (hax ? " (HaX mode)" : string.Empty);
        Font = Ui.Body;
        StartPosition = FormStartPosition.CenterParent;
        ShowIcon = false;
        Size = new Size(940, 780);
        MinimumSize = new Size(820, 600);

        BuildLayout();
        LoadMember();
        for (int i = 0; i < TeamSize; i++)
            UpdateSlotButton(i);
        FormClosing += ConfirmClose;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Header
        var header = Ui.Column(
            Ui.Text("Build your team", Ui.Heading),
            Ui.Text("Click a space on the left, then choose the Pokémon and its details on the right. " +
                    "Nothing changes in your game until you click \"Add team to my game\" at the bottom.", Ui.Body, Ui.Hint, 860));
        header.Padding = new Padding(12, 10, 12, 8);
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(header, 2);

        // Team slots
        var slots = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(12, 0, 0, 0) };
        slots.Controls.Add(Ui.Text("Your team", Ui.Bold));
        for (int i = 0; i < TeamSize; i++)
        {
            int index = i;
            var b = new Button
            {
                Size = new Size(210, 62),
                TextAlign = ContentAlignment.MiddleLeft,
                ImageAlign = ContentAlignment.MiddleLeft,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                Font = Ui.Body,
                Margin = new Padding(0, 0, 0, 5),
            };
            b.Click += (_, _) => SelectSlot(index);
            SlotButtons[i] = b;
            slots.Controls.Add(b);
        }
        root.Controls.Add(slots, 0, 1);

        BuildEditor();
        root.Controls.Add(Editor, 1, 1);

        // Bottom bar
        var showdown = Ui.Column(
            Ui.Text("Pokémon Showdown", Ui.Bold),
            Ui.Row(Button("Paste a team from Showdown", PasteTeam), Button("Copy team for Showdown", CopyTeam)));
        var add = Ui.Button("Add team to my game", big: true);
        add.Click += (_, _) => AddToGame();
        var game = Ui.Column(Ui.Text("Put them in your game", Ui.Bold), Picker, add);
        if (Ui.BlankSaveWarning(SAV, 420) is { } warning)
            game.Controls.Add(warning);
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Padding = new Padding(12, 8, 12, 12) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bottom.Controls.Add(showdown, 0, 0);
        bottom.Controls.Add(game, 1, 0);
        root.Controls.Add(bottom, 0, 2);
        root.SetColumnSpan(bottom, 2);

        Controls.Add(root);
    }

    private static Button Button(string text, Action click)
    {
        var b = Ui.Button(text);
        b.Click += (_, _) => click();
        return b;
    }

    private void BuildEditor()
    {
        RemoveButton.Click += (_, _) => RemoveCurrent();
        Editor.Controls.Add(Ui.Row(EditorTitle, RemoveButton));

        // Pokémon
        SpeciesBox.Items.AddRange([.. Data.Species]);
        SpeciesBox.SelectionChangeCommitted += (_, _) => SpeciesChosen();
        SpeciesBox.Validated += (_, _) => SpeciesChosen();
        SpeciesBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { SpeciesChosen(); e.SuppressKeyPress = true; } };
        Editor.Controls.Add(Section("Pokémon", "Start typing a name, or click the arrow to pick from the list.", SpeciesBox));

        FormBox.SelectedIndexChanged += (_, _) => { if (!Loading) FormChosen(); };
        FormRow = Section("Form", "Some Pokémon come in different forms.", FormBox);
        Editor.Controls.Add(FormRow);
        DetailSections.Add(FormRow);

        NicknameBox.TextChanged += (_, _) => Edit(m => m.Nickname = NicknameBox.Text.Trim());
        LevelBox.ValueChanged += (_, _) => Edit(m => m.Level = (byte)LevelBox.Value);
        ShinyBox.CheckedChanged += (_, _) => Edit(m => m.Shiny = ShinyBox.Checked, refreshSlot: true);
        AddDetail(Section("Nickname and level", "Leave the nickname empty to use the Pokémon's name.",
            Ui.Text("Nickname:"), NicknameBox, Ui.Text("Level:"), LevelBox, ShinyBox));

        // Ability
        AbilityBox.SelectedIndexChanged += (_, _) => Edit(m => m.Ability = Ui.SelectedValue(AbilityBox) ?? m.Ability);
        AllAbilitiesBox.Visible = HaX;
        AllAbilitiesBox.CheckedChanged += (_, _) => { if (!Loading) RefreshAbilities(); };
        AddDetail(Section("Ability", "A special power that works on its own during battle.", AbilityBox, AllAbilitiesBox));

        // Item
        ItemBox.Items.AddRange([.. Data.Items]);
        ItemBox.SelectedIndexChanged += (_, _) => Edit(m => m.HeldItem = Ui.SelectedValue(ItemBox) ?? m.HeldItem, refreshSlot: true);
        ItemBox.Validated += (_, _) => Edit(m => m.HeldItem = Ui.SelectedValue(ItemBox) ?? m.HeldItem);
        AddDetail(Section("Held item", "Something it carries into battle. Start typing to search.", ItemBox));

        // Nature
        NatureBox.Items.AddRange([.. Data.Natures]);
        NatureBox.SelectedIndexChanged += (_, _) => Edit(m => m.Nature = (Nature)(Ui.SelectedValue(NatureBox) ?? (int)Nature.Random));
        AddDetail(Section("Nature", "Raises one stat a little and lowers another. Pick one that boosts the stat it uses most.", NatureBox));

        // Moves
        foreach (var box in MoveBoxes)
        {
            var b = box;
            b.SelectedIndexChanged += (_, _) => Edit(m => SaveMoves());
            b.Validated += (_, _) => Edit(m => SaveMoves());
        }
        AllMovesBox.CheckedChanged += (_, _) => { if (!Loading) RefreshMoves(); };
        SuggestMovesButton.Click += (_, _) => { if (Team[Current] is { } m) { SuggestMoves(m); LoadMember(); MarkChanged(); } };
        var moveGrid = Ui.Column(Ui.Row(MoveBoxes[0], MoveBoxes[1]), Ui.Row(MoveBoxes[2], MoveBoxes[3]));
        var movesSection = Section("Moves", "Up to 4 moves. The lists only show moves this Pokémon can learn.", moveGrid);
        var moveOptions = Ui.Row(SuggestMovesButton, AllMovesBox);
        AllMovesBox.Margin = new Padding(4, 10, 0, 0);
        movesSection.Controls.Add(moveOptions);
        movesSection.Controls.SetChildIndex(moveOptions, 2);
        AddDetail(movesSection);

        // Training (EVs)
        TrainingBox.Items.AddRange(TrainingPreset.All);
        TrainingBox.SelectedIndexChanged += (_, _) => { if (!Loading) TrainingChosen(); };
        for (int i = 0; i < EvOrder.Length; i++)
        {
            var (name, index) = EvOrder[i];
            var num = new NumericUpDown { Minimum = 0, Maximum = 252, Width = 60, Font = Ui.Body, Increment = 4 };
            num.ValueChanged += (_, _) => { if (!Loading) EvChanged(index, (int)num.Value); };
            EvBoxes[index] = num;
            CustomEvs.Controls.Add(Ui.Column(Ui.Text(name, Ui.Small), num));
        }
        var training = Section("Training (EVs)", "Choose what it should be good at. This adds bonus points to those stats.", TrainingBox);
        training.Controls.Add(TrainingHint);
        training.Controls.Add(CustomEvs);
        training.Controls.Add(EvTotal);
        AddDetail(training);

        // Tera
        if (Data.HasTera)
        {
            TeraBox.Items.AddRange([.. Data.TeraTypes]);
            TeraBox.SelectedIndexChanged += (_, _) => Edit(m => m.TeraType = (MoveType)(Ui.SelectedValue(TeraBox) ?? (int)MoveType.Any));
            AddDetail(Section("Tera Type", "The type it turns into when it Terastallizes.", TeraBox));
        }
    }

    private void AddDetail(Control section)
    {
        DetailSections.Add(section);
        Editor.Controls.Add(section);
    }

    private static FlowLayoutPanel Section(string title, string hint, params Control[] controls)
    {
        var col = Ui.Column(Ui.Text(title, Ui.Big));
        var row = Ui.Row(controls);
        foreach (Control c in row.Controls)
        {
            if (c is Label l)
                l.Margin = new Padding(0, 5, 4, 0);
        }
        col.Controls.Add(row);
        col.Controls.Add(Ui.Text(hint, Ui.Small, Ui.Hint, 560));
        col.Margin = new Padding(0, 10, 0, 4);
        return col;
    }

    // Slots

    private void SelectSlot(int index)
    {
        Validate(); // commit anything half-typed in the current slot
        Current = index;
        LoadMember();
        for (int i = 0; i < TeamSize; i++)
            UpdateSlotButton(i);
    }

    private void UpdateSlotButton(int i)
    {
        var b = SlotButtons[i];
        var m = Team[i];
        b.Text = m is null
            ? "   + Add a Pokémon"
            : $"  {ShowdownImporter.DisplayName(m)}{Environment.NewLine}  Level {m.Level}{(m.Shiny ? "  ★" : string.Empty)}";
        b.Image = m is null ? null : Scale(TeamData.GetSprite(m.Species, m.Form, m.Shiny, m.HeldItem, SAV.Context));
        b.Font = i == Current ? Ui.Bold : Ui.Body;
        b.FlatStyle = i == Current ? FlatStyle.Flat : FlatStyle.Standard;
        b.FlatAppearance.BorderSize = 3;
        b.FlatAppearance.BorderColor = SystemColors.Highlight;
    }

    private static Image? Scale(Image? img)
    {
        if (img is null)
            return null;
        var bmp = new Bitmap(60, 48);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.DrawImage(img, new Rectangle(0, 0, 60, 48));
        return bmp;
    }

    private void RemoveCurrent()
    {
        if (Team[Current] is null)
            return;
        Team[Current] = null;
        // Close the gap so the team stays in order.
        var rest = Team.Where(t => t is not null).ToList();
        for (int i = 0; i < TeamSize; i++)
            Team[i] = i < rest.Count ? rest[i] : null;
        Current = Math.Min(Current, rest.Count);
        MarkChanged();
        LoadMember();
        for (int i = 0; i < TeamSize; i++)
            UpdateSlotButton(i);
    }

    // Loading a member into the controls

    private void LoadMember()
    {
        Loading = true;
        Editor.SuspendLayout();
        try
        {
            var m = Team[Current];
            foreach (var s in DetailSections)
                s.Visible = m is not null;
            RemoveButton.Visible = m is not null;

            if (m is null)
            {
                EditorTitle.Text = $"Space {Current + 1}: choose a Pokémon";
                SpeciesBox.SelectedIndex = -1;
                SpeciesBox.Text = string.Empty;
                return;
            }

            EditorTitle.Text = ShowdownImporter.DisplayName(m);
            Ui.SelectValue(SpeciesBox, m.Species);
            SpeciesBox.SelectionLength = 0;
            RefreshForms(m);
            NicknameBox.Text = m.Nickname;
            LevelBox.Value = Math.Clamp((int)m.Level, 1, 100);
            ShinyBox.Checked = m.Shiny;
            RefreshAbilities();
            SetSearchValue(ItemBox, m.HeldItem);
            Ui.SelectValue(NatureBox, m.Nature.IsFixed ? (int)m.Nature : (int)Nature.Random);
            RefreshMoves();
            LoadTraining(m);
            if (Data.HasTera)
                Ui.SelectValue(TeraBox, (int)m.TeraType);
        }
        finally
        {
            Editor.ResumeLayout();
            Loading = false;
        }
    }

    private static void SetSearchValue(ComboBox cb, int value)
    {
        var match = cb.Items.OfType<Choice>().FirstOrDefault(c => c.Value == value);
        if (match is not null)
            cb.SelectedItem = match;
        else
        {
            cb.SelectedIndex = -1;
            cb.Text = string.Empty;
        }
        if (cb.DropDownStyle == ComboBoxStyle.DropDown)
            cb.SelectionLength = 0;
    }

    private void RefreshForms(TeamMember m)
    {
        var forms = Data.GetForms(m.Species);
        FormBox.Items.Clear();
        FormBox.Items.AddRange([.. forms]);
        Ui.SelectValue(FormBox, m.Form);
        FormRow.Visible = forms.Count > 1;
    }

    private void RefreshAbilities()
    {
        if (Team[Current] is not { } m)
            return;
        bool wasLoading = Loading;
        Loading = true;
        var list = HaX && AllAbilitiesBox.Checked ? [.. Data.AllAbilities] : Data.GetAbilities(m.Species, m.Form);
        if (HaX && m.Ability > 0 && list.All(c => c.Value != m.Ability))
            list.Insert(0, new Choice(ShowdownImporter.AbilityName(m.Ability) + " (not normal for this Pokémon)", m.Ability));
        AbilityBox.Items.Clear();
        AbilityBox.Items.AddRange([.. list]);
        if (list.All(c => c.Value != m.Ability) && list.Count != 0)
            m.Ability = list[0].Value;
        Ui.SelectValue(AbilityBox, m.Ability);
        Loading = wasLoading;
    }

    private void RefreshMoves()
    {
        if (Team[Current] is not { } m)
            return;
        bool wasLoading = Loading;
        Loading = true;
        var list = AllMovesBox.Checked ? [.. Data.AllMoves] : Data.GetLearnableMoves(m.Species, m.Form);
        foreach (var move in m.Moves.Where(x => x != 0))
        {
            if (list.All(c => c.Value != move))
                list.Add(new Choice(TeamData.MoveName(move) + " (can't normally learn)", move));
        }
        Choice[] items = [new("(no move)", 0), .. list.OrderBy(c => c.Text)];
        for (int i = 0; i < 4; i++)
        {
            var box = MoveBoxes[i];
            box.BeginUpdate();
            box.Items.Clear();
            box.Items.AddRange(items);
            box.EndUpdate();
            SetSearchValue(box, m.Moves[i]);
        }
        Loading = wasLoading;
    }

    private void LoadTraining(TeamMember m)
    {
        var preset = TrainingPreset.Match(m.EVs);
        TrainingBox.SelectedItem = preset;
        TrainingHint.Text = preset.Hint;
        for (int i = 0; i < 6; i++)
            EvBoxes[i].Value = Math.Clamp(m.EVs[i], 0, 252);
        CustomEvs.Visible = preset == TrainingPreset.Custom;
        UpdateEvTotal(m);
    }

    private void UpdateEvTotal(TeamMember m)
    {
        int total = m.EVs.Sum();
        EvTotal.Visible = CustomEvs.Visible;
        EvTotal.Text = total > 510 ? $"Too many points: {total} of 510. The real games only allow 510 in total." : $"Points used: {total} of 510";
        EvTotal.ForeColor = total > 510 ? Ui.Warning : Ui.Hint;
    }

    // Saving changes from the controls

    private void Edit(Action<TeamMember> change, bool refreshSlot = false)
    {
        if (Loading || Team[Current] is not { } m)
            return;
        change(m);
        MarkChanged();
        EditorTitle.Text = ShowdownImporter.DisplayName(m);
        UpdateSlotButton(Current);
    }

    private void MarkChanged() => Unsaved = true;

    private void SpeciesChosen()
    {
        if (Loading)
            return;
        var value = Ui.SelectedValue(SpeciesBox);
        if (value is not { } species || species == 0)
            return;
        var m = Team[Current];
        if (m is not null && m.Species == species)
            return;

        if (m is null)
        {
            // Fill the first empty space so there are no gaps in the team.
            int index = Array.FindIndex(Team, t => t is null);
            Current = index < 0 ? Current : index;
            m = TeamMember.Create(SAV, (ushort)species);
            Team[Current] = m;
        }
        else
        {
            m.Species = (ushort)species;
            m.Form = 0;
            m.Nickname = string.Empty;
        }

        var abilities = Data.GetAbilities(m.Species, m.Form);
        m.Ability = abilities.Count != 0 ? abilities[0].Value : -1;
        SuggestMoves(m);
        MarkChanged();
        LoadMember();
        for (int i = 0; i < TeamSize; i++)
            UpdateSlotButton(i);
    }

    private void FormChosen()
    {
        if (Team[Current] is not { } m)
            return;
        m.Form = (byte)(Ui.SelectedValue(FormBox) ?? 0);
        MarkChanged();
        RefreshAbilities();
        RefreshMoves();
        UpdateSlotButton(Current);
    }

    private void SaveMoves()
    {
        if (Team[Current] is not { } m)
            return;
        for (int i = 0; i < 4; i++)
            m.Moves[i] = (ushort)(Ui.SelectedValue(MoveBoxes[i]) ?? m.Moves[i]);
    }

    /// <summary>Fills in the moves PKHeX would suggest for this Pokémon (usually its latest level-up moves).</summary>
    private void SuggestMoves(TeamMember m)
    {
        m.Moves = new ushort[4];
        var pk = ShowdownImporter.Build(SAV, m, HaX, [], includeParseErrors: false, Language);
        if (pk is null)
            return;
        try
        {
            Span<ushort> moves = stackalloc ushort[4];
            new LegalityAnalysis(pk).GetSuggestedCurrentMoves(moves);
            m.Moves = moves.ToArray();
        }
        catch
        {
            // leave the moves empty if PKHeX can't suggest any
        }
    }

    private void TrainingChosen()
    {
        if (Team[Current] is not { } m || TrainingBox.SelectedItem is not TrainingPreset preset)
            return;
        if (preset != TrainingPreset.Custom)
            m.EVs = [.. preset.EVs];
        MarkChanged();
        Loading = true;
        LoadTraining(m);
        CustomEvs.Visible = preset == TrainingPreset.Custom;
        UpdateEvTotal(m);
        Loading = false;
    }

    private void EvChanged(int index, int value)
    {
        if (Team[Current] is not { } m)
            return;
        m.EVs[index] = value;
        MarkChanged();
        UpdateEvTotal(m);
    }

    // Team actions

    private List<TeamMember> Members()
    {
        Validate();
        var list = Team.OfType<TeamMember>().ToList();
        foreach (var m in list)
            m.CompactMoves();
        return list;
    }

    private void CopyTeam()
    {
        var members = Members();
        if (members.Count == 0)
        {
            Tell("Add at least one Pokémon to your team first.");
            return;
        }
        var text = string.Join(Environment.NewLine + Environment.NewLine, members.Select(m => m.ToShowdownText(SAV, HaX).Trim()));
        Clipboard.SetText(text);
        Unsaved = false;
        Tell("Your team is copied!\n\nIn Pokémon Showdown: go to Teambuilder, click \"New Team\", click \"Import from text\", " +
             "press Ctrl+V to paste, then click \"Save\".");
    }

    private void PasteTeam()
    {
        if (!Clipboard.ContainsText())
        {
            Tell("There's nothing copied yet.\n\nIn Showdown, open your team, click Import/Export, select all the text (Ctrl+A) and copy it (Ctrl+C). Then click this again.");
            return;
        }
        var text = Clipboard.GetText();
        UseWaitCursor = true;
        // Links are downloaded by PKHeX, so do it in the background to keep the window responsive.
        Ui.RunInBackground(this, () => ShowdownImporter.ParseTeam(text, out _),
            done: sets => { UseWaitCursor = false; FinishPaste(sets); },
            failed: ex =>
            {
                UseWaitCursor = false;
                Tell("Couldn't read that team link. Check your internet connection, or copy the team text instead.\n\n" + ex.Message);
            });
    }

    private void FinishPaste(List<ShowdownSet> sets)
    {

        if (sets.Count == 0)
        {
            Tell("What's copied doesn't look like a Showdown team.\n\nIn Showdown, open your team, click Import/Export, and copy all of the text in the box.");
            return;
        }
        if (Team.Any(t => t is not null) &&
            MessageBox.Show(this, "Replace the team you're building with the one you copied?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        Array.Clear(Team);
        int i = 0;
        foreach (var set in sets.Where(s => s.Species <= SAV.MaxSpeciesID).Take(TeamSize))
            Team[i++] = TeamMember.From(set, SAV.Context);
        Current = 0;
        MarkChanged();
        LoadMember();
        for (int s = 0; s < TeamSize; s++)
            UpdateSlotButton(s);
        if (sets.Count > TeamSize)
            Tell($"Your copied team had {sets.Count} Pokémon. A team holds 6, so only the first 6 were added.");
    }

    private void AddToGame()
    {
        var members = Members();
        if (members.Count == 0)
        {
            Tell("Add at least one Pokémon to your team first.");
            return;
        }

        int free = Picker.FreeSpaces;
        if (free == 0)
        {
            Tell($"There's no free space in {Picker.Describe()}. Pick a different place.");
            return;
        }
        if (free < members.Count &&
            MessageBox.Show(this, $"There's only room for {free} of your {members.Count} Pokémon in {Picker.Describe()}.\n\nAdd the first {free} anyway?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var results = ShowdownImporter.ImportTeam(SAV, members.Cast<IBattleTemplate>().ToList(), Picker.Destination, Picker.StartBox, HaX, Language);
        if (results.Any(r => r.Imported))
        {
            ImportedAny = true;
            Unsaved = false;
        }
        Picker.RefreshCounts();
        ShowResults(results);
    }

    private void ShowResults(List<SetImportResult> results)
    {
        int added = results.Count(r => r.Imported);
        using var done = new Form
        {
            Text = "Team Builder",
            Font = Ui.Body,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(680, 480),
            ShowIcon = false,
            MinimizeBox = false,
            MaximizeBox = false,
        };
        var body = Ui.Column(Ui.Text(added == 0 ? "Nothing was added" : $"Added {added} Pokémon!", Ui.Heading));
        body.Padding = new Padding(16);
        ResultsView.Fill(body, results, ExportSave, done);
        var close = Ui.Button("Close");
        close.DialogResult = DialogResult.Cancel;
        body.Controls.Add(close);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(body);
        done.Controls.Add(scroll);
        done.CancelButton = close;
        done.ShowDialog(this);
    }

    private void ConfirmClose(object? sender, FormClosingEventArgs e)
    {
        if (!Unsaved || !Team.Any(t => t is not null))
            return;
        var answer = MessageBox.Show(this,
            "You haven't added this team to your game or copied it for Showdown yet. If you close now, it will be lost.\n\nClose anyway?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes)
            e.Cancel = true;
    }

    private void Tell(string message) => MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
}
