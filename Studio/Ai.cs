using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using ThreeCore;
using static Studio.L;

namespace Studio;

public partial class MainWindow
{
    JsonArray? proposal;
    string? proposedRevision;
    async void AskAi(object sender, RoutedEventArgs e)
    {
        if (running != null || string.IsNullOrWhiteSpace(Prompt.Text)) return;
        if (string.IsNullOrWhiteSpace(settings.Endpoint) || string.IsNullOrWhiteSpace(settings.Model))
        {
            MessageBox.Show(this,T("AISetup"),T("Assistant"));
            Guard(Preferences);
            return;
        }
        using var cts = new CancellationTokenSource();
        running = cts;
        AskButton.IsEnabled = ApplyProposal.IsEnabled = false;
        Proposal.Text = "…";
        UpdateStatus("Assistant");
        try
        {
            proposedRevision = Wire.Revision(project);
            proposal = await Assistant.Propose(settings,project.Copy(),Prompt.Text,cts.Token);
            Proposal.Text = proposal.ToJsonString(Wire.Json);
            ApplyProposal.IsEnabled = proposal.Count > 0;
        }
        catch (OperationCanceledException) { Proposal.Clear(); }
        catch (Exception error) { Proposal.Text = error.Message; }
        finally
        {
            AskButton.IsEnabled = true;
            running = null;
            UpdateStatus("Ready");
        }
    }
    void CommitAi(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (proposal == null) return;
        if (Wire.Revision(project) != proposedRevision) throw new InvalidOperationException(T("Conflict"));
        Commit(Operations.Apply(project,proposal));
        ApplyProposal.IsEnabled = false;
        ChangeTab(0);
    });
}
