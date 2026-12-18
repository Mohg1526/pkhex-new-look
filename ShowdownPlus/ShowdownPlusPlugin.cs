using System.Reflection;
using PKHeX.Core;
using ShowdownPlus.NewLook;

namespace ShowdownPlus;

/// <summary>
/// PKHeX plugin entry point. PKHeX finds this class in the plugins folder and calls <see cref="Initialize"/>.
/// Adds a "Teams" menu to the top of PKHeX with an import wizard and a team builder.
/// </summary>
public sealed class ShowdownPlusPlugin : IPlugin
{
    public string Name => "Showdown+";
    public int Priority => 100;

    public ISaveFileProvider SaveFileEditor { get; private set; } = null!;
    private IPKMView Editor = null!;
    private ToolStripMenuItem? Menu;
    private ToolStripItem? ExportSaveItem;
    private string Language = "en";

    /// <summary>Whether the built-in "Import Set from Clipboard" (Ctrl+T) uses Showdown+.</summary>
    private bool SingleImportHooked;

    private ToolStrip MenuStrip = null!;
    private Form? MainForm;
    private Shell? NewLookShell;
    private bool NewLookStale = true;
    private Size ClassicSize, ClassicMinimum;
    private FormWindowState ClassicState;
    private bool ClassicMaximizeBox;
    private ToolStripMenuItem? SwitchItem;

    /// <summary>Folder next to the plugin for saved teams and settings.</summary>
    internal static string DataFolder
    {
        get
        {
            string? dir = null;
            try { dir = Path.GetDirectoryName(typeof(ShowdownPlusPlugin).Assembly.Location); }
            catch { }
            if (string.IsNullOrEmpty(dir))
                dir = Path.Combine(Application.StartupPath, "plugins");
            return Path.Combine(dir, "ShowdownPlus");
        }
    }

    /// <summary>The new look is on unless Classic view was picked last time.</summary>
    private static bool NewLookWanted
    {
        get
        {
            return !string.Equals(Prefs.Get(DataFolder, "view"), "classic", StringComparison.OrdinalIgnoreCase);
        }
        set => Prefs.Set(DataFolder, "view", value ? "new" : "classic");
    }

    public void Initialize(params object[] args)
    {
        SaveFileEditor = args.OfType<ISaveFileProvider>().First();
        Editor = args.OfType<IPKMView>().First();
        var menuStrip = args.OfType<ToolStrip>().First();

        MenuStrip = menuStrip;
        ExportSaveItem = menuStrip.Items.Find("Menu_ExportSAV", true).FirstOrDefault();
        AddMenu(menuStrip);
        SingleImportHooked = HookSingleImport();
        UpdateMenu();

        MainForm = menuStrip.FindForm();
        if (MainForm is not null && NewLookWanted)
        {
            // Wait until PKHeX has finished building its window, then cover it with the new look.
            if (MainForm.IsHandleCreated)
                ShowNewLook(save: false);
            else
                MainForm.Load += (_, _) => ShowNewLook(save: false);
        }
    }

    public void NotifySaveLoaded()
    {
        UpdateMenu();
        NewLookStale = true;
        if (NewLookShell is { Visible: true } shell)
        {
            shell.Reset();
            NewLookStale = false;
        }
    }

    public void NotifyDisplayLanguageChanged(string language) => Language = language;

    public bool TryLoadFile(string filePath) => false;

    private void AddMenu(ToolStrip menuStrip)
    {
        Menu = new ToolStripMenuItem("Teams") { Name = "Menu_ShowdownPlus" };
        Menu.DropDownItems.Add(Item("Bring in a team from Showdown...", "Menu_ShowdownPlusImport", () => OpenImport()));
        Menu.DropDownItems.Add(Item("Team Builder...", "Menu_ShowdownPlusBuilder", () => OpenBuilder()));
        Menu.DropDownItems.Add(new ToolStripSeparator());
        Menu.DropDownItems.Add(Item("How to use", "Menu_ShowdownPlusHelp", ShowHelp));
        Menu.DropDownItems.Add(new ToolStripSeparator());
        SwitchItem = Item("Switch to the new look", "Menu_ShowdownPlusNewLook", () => ShowNewLook(save: true));
        SwitchItem.Font = new Font(SwitchItem.Font, FontStyle.Bold);
        Menu.DropDownItems.Add(SwitchItem);

        // Put "Teams" right after "Tools" so it's easy to spot.
        var tools = menuStrip.Items.Find("Menu_Tools", false).FirstOrDefault();
        int index = tools is null ? menuStrip.Items.Count : menuStrip.Items.IndexOf(tools) + 1;
        menuStrip.Items.Insert(index, Menu);
    }

    private static ToolStripMenuItem Item(string text, string name, Action click)
    {
        var item = new ToolStripMenuItem(text) { Name = name };
        item.Click += (_, _) => click();
        return item;
    }

    private void UpdateMenu()
    {
        if (Menu is null)
            return;
        var sav = SaveFileEditor.SAV;
        bool usable = sav.HasParty || sav.HasBox;
        foreach (ToolStripItem item in Menu.DropDownItems)
        {
            if (item.Name is "Menu_ShowdownPlusImport" or "Menu_ShowdownPlusBuilder")
                item.Enabled = usable;
        }
    }

    /// <summary>Covers PKHeX's window with the new look. Everything underneath keeps working.</summary>
    private void ShowNewLook(bool save)
    {
        if (MainForm is null)
            return;
        if (save)
            NewLookWanted = true;
        if (NewLookShell is null)
        {
            NewLookShell = new Shell(new Host(this));
            MainForm.Controls.Add(NewLookShell);
        }
        ClassicSize = MainForm.Size;
        ClassicMinimum = MainForm.MinimumSize;
        ClassicState = MainForm.WindowState;
        ClassicMaximizeBox = MainForm.MaximizeBox;
        MainForm.MaximizeBox = true; // the new look stretches to fill the screen
        MenuStrip.Visible = false;
        NewLookShell.Visible = true;
        NewLookShell.BringToFront();
        if (NewLookStale || save)
        {
            NewLookShell.Reset();
            NewLookStale = false;
        }

        // The new look needs a bigger window than PKHeX's own.
        var area = System.Windows.Forms.Screen.FromControl(MainForm).WorkingArea;
        var min = new Size(Math.Min(1100, area.Width), Math.Min(720, area.Height));
        MainForm.MinimumSize = min;
        if (MainForm.WindowState == FormWindowState.Normal && (MainForm.Width < 1280 || MainForm.Height < 820))
        {
            var size = new Size(Math.Min(1320, area.Width), Math.Min(860, area.Height));
            MainForm.Bounds = new Rectangle(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height);
        }
        NewLookShell.Focus();
        NewLookShell.TourSoon(); // the first time only
    }

    /// <summary>Back to PKHeX's own window, as it was.</summary>
    private void ShowClassic()
    {
        if (MainForm is null || NewLookShell is null)
            return;
        if (NewLookShell.Current is { } screen && !screen.CanLeave())
            return;
        NewLookWanted = false;
        NewLookShell.Visible = false;
        MenuStrip.Visible = true;
        if (MainForm.WindowState == FormWindowState.Maximized && ClassicState != FormWindowState.Maximized)
            MainForm.WindowState = FormWindowState.Normal;
        MainForm.MaximizeBox = ClassicMaximizeBox;
        MainForm.MinimumSize = ClassicMinimum;
        if (MainForm.WindowState == FormWindowState.Normal && ClassicState == FormWindowState.Normal && !ClassicSize.IsEmpty)
        {
            var center = new Point(MainForm.Left + MainForm.Width / 2, MainForm.Top + MainForm.Height / 2);
            MainForm.Bounds = new Rectangle(center.X - ClassicSize.Width / 2, center.Y - ClassicSize.Height / 2, ClassicSize.Width, ClassicSize.Height);
        }
        SaveFileEditor.ReloadSlots();
        NewLookStale = true;
    }

    /// <summary>What the new look uses to reach PKHeX.</summary>
    private sealed class Host(ShowdownPlusPlugin plugin) : IHost
    {
        public SaveFile SAV => plugin.SaveFileEditor.SAV;
        public bool HaX => plugin.Editor.HaX;
        public string Language => plugin.Language;
        public string DataFolder => ShowdownPlusPlugin.DataFolder;
        public void SlotsChanged() => plugin.SaveFileEditor.ReloadSlots();
        public void SaveToGame() => plugin.ExportSave?.Invoke();
        public void ShowClassic() => plugin.ShowClassic();

        public void OpenSave()
        {
            var open = plugin.MenuStrip.Items.Find("Menu_Open", true).FirstOrDefault();
            open?.PerformClick();
        }

        /// <summary>PKHeX's own save-editor buttons that this game shows (Pokédex, event flags, and so on).</summary>
        public IReadOnlyList<GameTool> GameTools()
        {
            var list = new List<GameTool>();
            if (plugin.SaveFileEditor is not Control editor)
                return list;
            var seen = new HashSet<string>();
            void Add(Control c)
            {
                if (c is Button b && b.Name.StartsWith("B_") && ToolsScreen.Shows(b.Name, SAV) && b.Enabled && seen.Add(b.Name))
                    list.Add(new GameTool(b.Name, b.Text.Replace("&", "").Trim(), b.Image));
            }
            foreach (var flp in editor.Controls.Find("FLP_SAVtools", true))
            {
                foreach (Control c in flp.Controls)
                    Add(c);
            }
            foreach (var name in ExtraTools)
            {
                foreach (var c in editor.Controls.Find(name, true))
                    Add(c);
            }
            return list;
        }

        /// <summary>
        /// Switches PKHeX between its normal (legal) mode and HaX, without restarting, the same way PKHeX sets it up at start.
        /// Also remembered for next time (PKHeX's "Force HaX on launch" setting).
        /// </summary>
        public bool SetHaX(bool on, out string? problem)
        {
            problem = null;
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            try
            {
                var main = plugin.MainForm ?? throw new InvalidOperationException("PKHeX's window isn't ready.");
                var winforms = main.GetType().Assembly;
                var program = winforms.GetType("PKHeX.WinForms.Program") ?? throw new InvalidOperationException("PKHeX's program settings weren't found.");
                var haxProp = program.GetProperty("HaX", Any) ?? throw new InvalidOperationException("PKHeX's HaX setting wasn't found.");
                haxProp.SetValue(null, on);

                // The two editors keep their own copy.
                plugin.Editor.GetType().GetProperty("HaX", Any)?.SetValue(plugin.Editor, on);
                plugin.SaveFileEditor.GetType().GetField("HaX", Any)?.SetValue(plugin.SaveFileEditor, on);
                if (main.GetType().GetField("PB_Legal", Any)?.GetValue(main) is Control legal)
                    legal.Visible = !on;

                // Remembered for next time.
                var settings = program.GetProperty("Settings", Any)?.GetValue(null);
                var startup = settings?.GetType().GetProperty("Startup", Any)?.GetValue(settings);
                startup?.GetType().GetProperty("ForceHaXOnLaunch", Any)?.SetValue(startup, on);

                // Core rules: HaX allows any conversion; legal mode goes back to the user's own settings.
                if (on)
                    EntityConverter.AllowIncompatibleConversion = EntityCompatibilitySetting.AllowIncompatibleAll;
                else if (settings is not null)
                    main.GetType().GetMethod("ReloadProgramSettings", Any)?.Invoke(main, [settings, false]);

                // The lists of species, moves and items depend on the mode, and so do PKHeX's editors.
                var sav = SAV;
                GameInfo.FilteredSources = new FilteredGameDataSource(sav, GameInfo.Sources, on);
                main.GetType().GetMethod("ResetSAVPKMEditors", Any)?.Invoke(main, [sav]);
                if (main.GetType().GetMethod("GetProgramTitle", Any, [typeof(SaveFile)]) is { } title)
                    main.Text = (string)title.Invoke(main, [sav])!;
                plugin.SaveFileEditor.ReloadSlots();
                return HaX == on;
            }
            catch (TargetInvocationException ex)
            {
                problem = ex.InnerException?.Message ?? ex.Message;
            }
            catch (Exception ex)
            {
                problem = ex.Message;
            }
            return false;
        }

        /// <summary>Save-editor buttons that sit outside the tools panel but belong in the list.</summary>
        private static readonly string[] ExtraTools = ["B_VerifyCHK", "B_OpenTrainerInfo", "B_OpenItemPouch"];

        public bool OpenTool(string name, out string? problem)
        {
            problem = null;
            if (plugin.SaveFileEditor is not Control editor)
                return false;
            if (editor.Controls.Find(name, true).FirstOrDefault() is not Button button || !button.Enabled)
                return false;
            // The buttons sit on a tab that may be hidden, and a hidden button ignores PerformClick, so raise Click directly.
            var onClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
            if (onClick is null)
                return false;
            try
            {
                using (Skin.Scope())
                    onClick.Invoke(button, [EventArgs.Empty]);
            }
            catch (TargetInvocationException ex)
            {
                problem = ex.InnerException?.Message ?? ex.Message;
            }
            catch (Exception ex)
            {
                problem = ex.Message;
            }
            plugin.SaveFileEditor.ReloadSlots();
            return true;
        }
    }

    /// <summary>Clicks PKHeX's own File > Export SAV, after refreshing its box view.</summary>
    private Action? ExportSave => ExportSaveItem is null ? null : () =>
    {
        SaveFileEditor.ReloadSlots();
        // PKHeX quietly ignores Export SAV when it's switched off (for example with a blank save open), so say why.
        if (!ExportSaveItem.Enabled)
        {
            MessageBox.Show(
                "PKHeX has a blank save open, not your game's save, so there's nothing to save to your game.\n\n" +
                "Open your game's save with File > Open, then add the team again.",
                "Save my game", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        ExportSaveItem.PerformClick();
    };

    private void OpenImport()
    {
        List<TeamMember>? edit;
        using (var wizard = new ImportWizardForm(SaveFileEditor.SAV, Editor.HaX, Language, SaveFileEditor.CurrentBox, ExportSave))
        {
            wizard.ShowDialog();
            if (wizard.ImportedAny)
                SaveFileEditor.ReloadSlots();
            edit = wizard.DialogResult == DialogResult.Retry ? wizard.EditInBuilder : null;
        }
        if (edit is not null)
            OpenBuilder(edit);
    }

    private void OpenBuilder(IEnumerable<TeamMember>? start = null)
    {
        using var builder = new TeamBuilderForm(SaveFileEditor.SAV, Editor.HaX, Language, SaveFileEditor.CurrentBox, ExportSave, start);
        builder.ShowDialog();
        if (builder.ImportedAny)
            SaveFileEditor.ReloadSlots();
    }

    /// <summary>
    /// Replaces the editor's single-set import (used by Ctrl+T and Ctrl-clicking the species) with one that
    /// starts from a fresh Pokémon and handles abilities properly. PKHeX exposes this as a settable property.
    /// </summary>
    private bool HookSingleImport()
    {
        var prop = Editor.GetType().GetProperty("LoadShowdownSet", BindingFlags.Public | BindingFlags.Instance);
        if (prop is null || !prop.CanWrite || prop.PropertyType != typeof(Action<IBattleTemplate>))
            return false;
        prop.SetValue(Editor, new Action<IBattleTemplate>(LoadSingleSet));
        return true;
    }

    private void LoadSingleSet(IBattleTemplate set)
    {
        var notes = new List<ImportNote>();
        // PKHeX already listed any lines it couldn't read before calling this, so don't repeat them.
        var pk = ShowdownImporter.Build(SaveFileEditor.SAV, set, Editor.HaX, notes, includeParseErrors: false, Language, legalize: true);
        if (pk is not null)
            Editor.PopulateFields(pk);

        if (pk is null || notes.Any(n => n.IsProblem))
        {
            var text = string.Join(Environment.NewLine, notes.Select(n => (n.IsProblem ? "⚠ " : "✓ ") + n.Text));
            MessageBox.Show(text, "Import", MessageBoxButtons.OK, pk is null ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        }
    }

    private void ShowHelp()
    {
        var hook = SingleImportHooked
            ? "PKHeX's own Ctrl+T import also starts each Pokémon fresh with your trainer info."
            : "PKHeX's own Ctrl+T import works as normal in this version.";
        MessageBox.Show(
            "TEAMS MENU\n\n" +
            "Bring in a team from Showdown\n" +
            "   Copy your team in Pokémon Showdown (Teambuilder > your team > Import/Export), then follow the steps. " +
            "You'll see each Pokémon before anything is added, and nothing already in your game is replaced.\n\n" +
            "Team Builder\n" +
            "   Make a team by picking from lists, without any Showdown text. When you're done, add it to your game, " +
            "or copy it to use in Showdown.\n\n" +
            "Saving\n" +
            "   After adding Pokémon, click \"Save my game now\" (or File > Export SAV) so your game gets them.\n\n" +
            "HaX mode\n" +
            "   Abilities can be anything you like, even ones the Pokémon can't normally have.\n\n" +
            hook,
            "How to use Teams", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
