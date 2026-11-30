using System.ComponentModel;
using System.Collections.ObjectModel;
using Watershield.Core.Telemetry;

namespace Watershield.App.ViewModels;

public sealed class DashboardViewModel : INotifyPropertyChanged
{
    private int pageIndex;
    private DeviceRow? selectedDevice;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string UserName { get; private set; } = "Preview viewer";
    public bool CanAccessControls { get; private set; }

    public ObservableCollection<DeviceRow> Devices { get; } = [];

    public DeviceRow? SelectedDevice
    {
        get => selectedDevice;
        set
        {
            if (ReferenceEquals(selectedDevice, value))
            {
                return;
            }

            selectedDevice = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedDevice)));
        }
    }

    public void ApplySnapshot(SystemSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        foreach (DeviceSnapshot device in snapshot.Devices)
        {
            DeviceRow? row = Devices.FirstOrDefault(existing => existing.Id == device.DeviceId);
            if (row is null)
            {
                row = new DeviceRow(device.DeviceId, device.Name, device.Status, device.Quality);
                row.Update(device);
                Devices.Add(row);
            }
            else
            {
                row.Update(device);
            }
        }

        var currentIds = snapshot.Devices.Select(device => device.DeviceId).ToHashSet();
        foreach (DeviceRow removed in Devices.Where(row => !currentIds.Contains(row.Id)).ToArray())
        {
            Devices.Remove(removed);
        }

        if (SelectedDevice is null || !Devices.Contains(SelectedDevice))
        {
            SelectedDevice = Devices.FirstOrDefault();
        }
    }

    public int PageIndex
    {
        get => pageIndex;
        set
        {
            int next = value == 3 && !CanAccessControls
                ? 0
                : Math.Clamp(value, 0, 3);

            if (pageIndex == next)
            {
                return;
            }

            pageIndex = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PageIndex)));
        }
    }

    public void SetSession(string userName, bool canControl)
    {
        UserName = userName;
        CanAccessControls = canControl;

        if (!canControl && PageIndex == 3)
        {
            PageIndex = 0;
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UserName)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanAccessControls)));
    }
}
