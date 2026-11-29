using System.ComponentModel;

namespace Watershield.App.ViewModels;

public sealed class DashboardViewModel : INotifyPropertyChanged
{
    private int pageIndex;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string UserName { get; private set; } = "Preview viewer";
    public bool CanAccessControls { get; private set; }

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
