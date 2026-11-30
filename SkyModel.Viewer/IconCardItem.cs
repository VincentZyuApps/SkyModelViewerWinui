using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using SkyModel.Core.Icons;

namespace SkyModel.Viewer;

public sealed class IconCardItem : INotifyPropertyChanged
{
    private ImageSource? _iconSource;
    private SkyIconImage? _image;
    private bool _canCopy;

    public IconCardItem(SkyOutfitEntry entry, SkyAtlasRegion? region)
    {
        Entry = entry;
        Region = region;
    }

    public SkyOutfitEntry Entry { get; }

    public SkyAtlasRegion? Region { get; }

    public string Meta => string.Join(
        " · ",
        new[] { Entry.Type, Entry.Season }.Where(value => !string.IsNullOrWhiteSpace(value)));

    public ImageSource? IconSource
    {
        get => _iconSource;
        private set
        {
            if (ReferenceEquals(_iconSource, value))
            {
                return;
            }

            _iconSource = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ImageVisibility));
            OnPropertyChanged(nameof(FallbackVisibility));
        }
    }

    public SkyIconImage? Image => _image;

    public bool CanCopy
    {
        get => _canCopy;
        private set
        {
            if (_canCopy == value)
            {
                return;
            }

            _canCopy = value;
            OnPropertyChanged();
        }
    }

    public Visibility ImageVisibility => IconSource is null ? Visibility.Collapsed : Visibility.Visible;

    public Visibility FallbackVisibility => IconSource is null ? Visibility.Visible : Visibility.Collapsed;

    public void SetIcon(SkyIconImage image, ImageSource source)
    {
        _image = image;
        IconSource = source;
        CanCopy = true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
