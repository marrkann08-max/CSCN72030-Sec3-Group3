using System.IO;
using Watershield.App.Crew;
using Watershield.Core.Crew;
using Watershield.Core.History;
using Watershield.Core.Security;
using Watershield.Core.Telemetry;

namespace Watershield.App;

public partial class MainWindow
{
    private CrewAssignmentStore? crewAssignments;
    private AuthService? crewAuth;
    private FieldCrewWindow? crewWindow;
    private SystemSnapshot? crewSnapshot;

    private void ConfigureCrew(AuthService auth)
    {
        crewAuth = auth;
        crewAssignments = new CrewAssignmentStore(Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "WATERSHIELD", "crew-assignments.json"));
        if (auth.Current?.Role == UserRole.FieldCrew)
            Loaded += (_, _) => ShowCrewRoute();
    }

    private void ShowCrewRoute()
    {
        if (crewAuth?.Current?.Role != UserRole.FieldCrew) return;
        if (crewWindow is null)
        {
            crewWindow = new FieldCrewWindow { Owner = this };
            crewWindow.Closed += (_, _) => crewWindow = null;
        }
        crewWindow.Show(); crewWindow.Activate();
        RefreshCrew();
    }

    private void RefreshCrew(SystemSnapshot? snapshot = null)
    {
        if (snapshot is not null) crewSnapshot = snapshot;
        if (crewWindow is null) return;
        if (crewAuth?.Current is not { Role: UserRole.FieldCrew } session || session.Username != authenticatedUser)
        {
            crewWindow.Unavailable("Field Crew session required");
            return;
        }
        try
        {
            var assignment = crewAssignments!.Find(session.Username);
            if (assignment is null) { crewWindow.Unavailable("No active assignment"); return; }
            if (crewSnapshot is null || roads is null) { crewWindow.Unavailable("Waiting for current readings"); return; }
            crewWindow.Update(FieldCrewStatusMapper.Map(session, assignment, crewSnapshot, roads, alarmManager.GetAll()));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { crewWindow.Unavailable("Assignment unavailable. Ask your Administrator to check the assignment."); }
    }

    private void ManageCrew(AuthService auth, IEventRepository repository, EventLogger logger)
    {
        try
        {
            auth.Require(Permission.ManageUsers);
            if (roads is null || crewSnapshot is null) throw new InvalidOperationException("Wait for the first device reading.");
            new CrewAssignmentWindow(auth, repository, logger, crewAssignments!, roads, () => crewSnapshot)
                { Owner = this }.ShowDialog();
        }
        catch (Exception error) when (error is UnauthorizedAccessException or InvalidOperationException)
        { ProblemText.Text = error.Message; }
    }
}
