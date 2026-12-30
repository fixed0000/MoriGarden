using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private Panel specialMarksPanel = null!;
    private Label specialMarksHeading = null!;
    private RichTextLabel specialMarksText = null!;

    private void BuildSpecialMarksUi(Control ui)
    {
        var open = new Button { Text = "Special Marks", Position = new(43, 572), Size = new(215, 32) };
        details.AddChild(open);
        open.Pressed += OpenSpecialMarks;
        specialMarksPanel = Panel(ui, new(330, 135, 620, 465), new Color(.97f, .95f, .89f, .98f));
        specialMarksPanel.MouseFilter = Control.MouseFilterEnum.Stop;
        specialMarksPanel.Hide();
        specialMarksHeading = Text(specialMarksPanel, "Special Marks", 22, new(22, 16, 465, 41), GardenArt.Ink);
        var close = new Button { Text = "Close", Position = new(500, 18), Size = new(96, 32) };
        specialMarksPanel.AddChild(close);
        close.Pressed += specialMarksPanel.Hide;
        specialMarksText = new RichTextLabel { Position = new(24, 78), Size = new(568, 355), BbcodeEnabled = false };
        specialMarksText.AddThemeColorOverride("default_color", GardenArt.Ink);
        specialMarksText.AddThemeFontSizeOverride("normal_font_size", 16);
        specialMarksPanel.AddChild(specialMarksText);
    }

    private void OpenSpecialMarks()
    {
        CloseCardSections();
        var subject = CardPet;
        var roster = ExpeditionRoster.Available(pet);
        specialMarksHeading.Text = $"{subject.Name} · Special Marks";
        specialMarksText.Text = subject.SpecialMarks.Count == 0 ? "No special marks yet." :
            string.Join("\n\n", subject.SpecialMarks.Select(mark =>
            {
                var definition = SpecialMarkCatalog.Find(mark.TypeId);
                string? other = mark.RelatedPetId == null ? mark.RelatedCharacterId :
                    roster.FirstOrDefault(member => member.Id == mark.RelatedPetId)?.State.Name ?? mark.RelatedPetId;
                return $"{definition?.Name ?? mark.TypeId}   ·   {definition?.Category ?? "Other"}\n" +
                    $"{definition?.Description}\n" +
                    (other == null ? "" : $"With {other}\n") +
                    $"Recorded at {mark.EarnedAtSeconds:N0} s of active life\n{mark.Circumstances}" +
                    (mark.EventOrMissionId == null ? "" : $"\nEvent or mission: {mark.EventOrMissionId}");
            }));
        specialMarksPanel.Show();
    }
}
