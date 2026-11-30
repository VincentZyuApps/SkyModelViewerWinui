using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using SkyModel.Core.Models;

namespace SkyModel.Viewer;

public sealed class MeshListItem : INotifyPropertyChanged
{
    private ImageSource? _iconSource;
    private bool _hasIcon;

    public MeshListItem(MeshCatalogEntry entry)
    {
        Entry = entry;
    }

    public MeshCatalogEntry Entry { get; }

    public string Name => Entry.Name;

    public string RelativePath => Entry.RelativePath;

    public ImageSource? IconSource
    {
        get => _iconSource;
        set
        {
            if (ReferenceEquals(_iconSource, value))
            {
                return;
            }

            _iconSource = value;
            OnPropertyChanged();
        }
    }

    public bool HasIcon
    {
        get => _hasIcon;
        set
        {
            if (_hasIcon == value)
            {
                return;
            }

            _hasIcon = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IconVisibility));
            OnPropertyChanged(nameof(FallbackVisibility));
        }
    }

    public Visibility IconVisibility => HasIcon ? Visibility.Visible : Visibility.Collapsed;

    public Visibility FallbackVisibility => HasIcon ? Visibility.Collapsed : Visibility.Visible;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
