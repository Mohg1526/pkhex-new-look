using PKHeX.Core;

namespace ShowdownPlus;

/// <summary>
/// Step-by-step window for bringing a Showdown team into the game:
/// 1. paste it, 2. check it, 3. choose where it goes, 4. done (and how to save).
/// </summary>
public sealed class ImportWizardForm : Form
{
    private readonly SaveFile SAV;
    private readonly bool HaX;
    private readonly string Language;
    private readonly Action? ExportSave;

    private readonly Label StepLabel = Ui.Text(string.Empty, Ui.Small, Ui.Hint);
    private readonly Label Title = Ui.Text(string.Empty, Ui.Heading);
    private readonly Panel Body = new() { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 4, 16, 8) };
    private readonly Button BackButton = Ui.Button("< Back");
    private readonly Button NextButton = Ui.Button("Next >", big: true);

    private readonly TextBox Input = new()
    {
        Multiline = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = false,
        Width = 620,
        Height = 150,
        Font = new Font(FontFamily.GenericMonospace, 9.5f),
    };
    private readonly DestinationPicker Picker;

    private List<IBattleTemplate> Team = [];
    private int Unreadable;
    private List<SetImportResult> Results = [];
    private int Step;

    /// <summary>True once at least one Pokémon was written to the save.</summary>
    public bool ImportedAny { get; private set; }

    /// <summary>Set when the user chose to change the team in the Team Builder instead.</summary>
    public List<TeamMember>? EditInBuilder { get; private set; }

    public ImportWizardForm(SaveFile sav, bool hax, string language, int currentBox, Action? exportSave)
    {
        SAV = sav;
        HaX = hax;
        Language = language;
        ExportSave = exportSave;
        Picker = new DestinationPicker(sav, currentBox);

        Text = "Bring a team in from Pokémon Showdown" + (hax ? " (HaX mode)" : string.Empty);
        Font = Ui.Body;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowIcon = false;
        Size = new Size(720, 640);
        MinimumSize = new Size(560, 480);

        var header = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16, 12, 16, 4), WrapContents = false };
        header.Controls.Add(StepLabel);
        header.Controls.Add(Title);

        var nav = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 8, 12, 12) };
        nav.Controls.Add(NextButton);
        nav.Controls.Add(BackButton);
        NextButton.Click += (_, _) => Next();
        BackButton.Click += (_, _) => ShowStep(Step - 1);

        Controls.Add(Body);
        Controls.Add(nav);
        Controls.Add(header);
        AcceptButton = NextButton;

        ShowStep(1);
    }

    private void ShowStep(int step)
    {
        Step = step;
        Body.SuspendLayout();
        Body.Controls.Clear();
        var content = Ui.Column();
        content.Dock = DockStyle.Top;
        BackButton.Visible = step is 2 or 3;
        AcceptButton = NextButton;

        switch (step)
        {
            case 1: BuildPasteStep(content); break;
            case 2: BuildCheckStep(content); break;
            case 3: BuildWhereStep(content); break;
            default: BuildDoneStep(content); break;
        }

        Body.Controls.Add(content);
        Body.ResumeLayout();
        Body.AutoScrollPosition = Point.Empty;
    }

    private void SetHeader(string step, string title)
    {
        StepLabel.Text = step;
        Title.Text = title;
    }

    // Step 1: paste
    private void BuildPasteStep(FlowLayoutPanel c)
    {
        SetHeader("Step 1 of 3", "Copy your team from Showdown");
        c.Controls.Add(Ui.Text("In Pokémon Showdown:", Ui.Bold));
        c.Controls.Add(Ui.Text("1.  Go to Teambuilder and open your team."));
        c.Controls.Add(Ui.Text("2.  Click \"Import/Export\" at the top of the team."));
        c.Controls.Add(Ui.Text("3.  Click in the text box, press Ctrl+A to select it all, then Ctrl+C to copy."));
        c.Controls.Add(Ui.Text("4.  Come back here and click the big button."));

        var paste = Ui.Button("Paste my team", big: true);
        paste.Margin = new Padding(0, 14, 0, 14);
        paste.Click += (_, _) =>
        {
            if (!Clipboard.ContainsText())
            {
                Tell("There's nothing copied yet. Copy your team in Showdown first (step 3), then click this again.");
                return;
            }
            Input.Text = Clipboard.GetText().Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            Next();
        };
        c.Controls.Add(paste);

        c.Controls.Add(Ui.Text("Or paste or type it here. A Showdown or Pokepaste team link works too:", Ui.Small, Ui.Hint));
        c.Controls.Add(Input);
        NextButton.Text = "Next >";
    }

    // Step 2: check
    private void BuildCheckStep(FlowLayoutPanel c)
    {
        SetHeader("Step 2 of 3", $"Check your team ({Team.Count} Pokémon)");
        c.Controls.Add(Ui.Text("This is what will be added. Anything marked ⚠ couldn't be done exactly as written.", maxWidth: 640));
        if (Unreadable != 0)
            c.Controls.Add(Ui.Text($"⚠ {Unreadable} part(s) of the text didn't look like a Pokémon and will be skipped.", Ui.Small, Ui.Warning));

        Results = ShowdownImporter.Preview(SAV, Team, HaX, Language);
        var cards = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(660, 0), WrapContents = true, Margin = new Padding(0, 8, 0, 0) };
        foreach (var r in Results)
            cards.Controls.Add(new PokemonCard(r));
        c.Controls.Add(cards);

        var edit = Ui.Button("Change something (open the Team Builder)");
        edit.Click += (_, _) =>
        {
            EditInBuilder = Team.Select(t => TeamMember.From(t, SAV.Context)).ToList();
            DialogResult = DialogResult.Retry;
            Close();
        };
        c.Controls.Add(edit);
        NextButton.Text = "Looks good >";
    }

    // Step 3: where
    private void BuildWhereStep(FlowLayoutPanel c)
    {
        SetHeader("Step 3 of 3", "Where should they go?");
        Picker.RefreshCounts();
        Picker.Margin = new Padding(0, 4, 0, 12);
        c.Controls.Add(Picker);
        c.Controls.Add(Ui.Text("They only go into empty spaces. Nothing already in your game gets replaced.", Ui.Small, Ui.Hint, 640));
        if (Ui.BlankSaveWarning(SAV) is { } warning)
        {
            warning.Margin = new Padding(0, 12, 0, 0);
            c.Controls.Add(warning);
        }
        NextButton.Text = "Add to my game";
    }

    // Step 4: done
    private void BuildDoneStep(FlowLayoutPanel c)
    {
        int added = Results.Count(r => r.Imported);
        SetHeader("Finished", added == 0 ? "Nothing was added" : $"Added {added} Pokémon!");
        ResultsView.Fill(c, Results, ExportSave, this);
        NextButton.Text = "Close";
    }

    private void Next()
    {
        switch (Step)
        {
            case 1:
                ReadTeam();
                break;
            case 2:
                ShowStep(3);
                break;
            case 3:
                AddToGame();
                break;
            default:
                DialogResult = ImportedAny ? DialogResult.OK : DialogResult.Cancel;
                Close();
                break;
        }
    }

    private void ReadTeam()
    {
        var text = Input.Text.Trim();
        if (text.Length == 0)
        {
            Tell("Paste your team first. Follow steps 1 to 4 above.");
            return;
        }

        NextButton.Enabled = false;
        UseWaitCursor = true;
        // Links are downloaded by PKHeX, so do it in the background to keep the window responsive.
        Ui.RunInBackground(this, () => (ShowdownImporter.ParseTeam(text, out var b), b),
            done: result =>
            {
                NextButton.Enabled = true;
                UseWaitCursor = false;
                Team = [.. result.Item1];
                Unreadable = result.Item2;
                if (Team.Count == 0)
                {
                    Tell("That doesn't look like a Showdown team.\n\nIn Showdown, open your team, click Import/Export, and copy all of the text in the box.");
                    return;
                }
                ShowStep(2);
            },
            failed: ex =>
            {
                NextButton.Enabled = true;
                UseWaitCursor = false;
                Tell("Couldn't read that team link. Check your internet connection, or paste the team text instead.\n\n" + ex.Message);
            });
    }

    private void AddToGame()
    {
        int free = Picker.FreeSpaces;
        int willFail = Results.Count(r => r.Entity is null);
        int needed = Team.Count - willFail;
        if (free == 0)
        {
            Tell($"There's no free space in {Picker.Describe()}. Pick a different place.");
            return;
        }
        if (free < needed)
        {
            var answer = MessageBox.Show(this,
                $"There's only room for {free} of your {needed} Pokémon in {Picker.Describe()}.\n\nAdd the first {free} anyway?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
                return;
        }

        Results = ShowdownImporter.ImportTeam(SAV, Team, Picker.Destination, Picker.StartBox, HaX, Language);
        ImportedAny |= Results.Any(r => r.Imported);
        ShowStep(4);
    }

    private void Tell(string message) => MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
}

/// <summary>The "all done" summary used by both the import window and the Team Builder.</summary>
internal static class ResultsView
{
    public static void Fill(FlowLayoutPanel c, List<SetImportResult> results, Action? exportSave, Form owner)
    {
        int added = results.Count(r => r.Imported);
        foreach (var r in results)
        {
            if (r.Imported)
                c.Controls.Add(Ui.Text($"✓  {r.Name}  →  {r.Location}", Ui.Body, Ui.Good));
            else
                c.Controls.Add(Ui.Text($"✗  {r.Name}: not added", Ui.Bold, Ui.Warning));
            foreach (var n in r.Notes.Where(n => n.IsProblem))
                c.Controls.Add(Ui.Text("      ⚠ " + n.Text, Ui.Small, Ui.Warning, 620));
        }
        if (added == 0)
            return;

        var important = Ui.Column(
            Ui.Text("One more thing: save your game", Ui.Big),
            Ui.Text("The Pokémon are in PKHeX now, but not in your game yet. Click the button below to save, " +
                    "then put the saved file back where your game or emulator keeps its save.", maxWidth: 620));
        important.Margin = new Padding(0, 18, 0, 4);
        c.Controls.Add(important);

        if (exportSave is not null)
        {
            var save = Ui.Button("Save my game now", big: true);
            save.Click += (_, _) =>
            {
                exportSave();
                owner.DialogResult = DialogResult.OK;
                owner.Close();
            };
            c.Controls.Add(save);
        }
        else
        {
            c.Controls.Add(Ui.Text("In PKHeX, click File > Export SAV.", Ui.Bold));
        }
    }
}
