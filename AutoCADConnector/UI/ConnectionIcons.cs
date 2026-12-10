using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AutoCADConnector.UI
{
    /// <summary>
    /// 16 and 32 pixel PNGs next to the assembly. AutoCAD scales a
    /// runtime DrawingVisual into the ribbon slot and the plug disappears.
    /// The PNGs come from UI\Icons\Generate-Icons.ps1.
    /// </summary>
    internal sealed class ConnectionIcons
    {
        private ConnectionIcons()
        {
            var folder = Path.Combine(
                Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "",
                "Icons");
            ConnectLarge = Load(Path.Combine(folder, "connect-32.png"));
            ConnectSmall = Load(Path.Combine(folder, "connect-16.png"));
            DisconnectLarge = Load(Path.Combine(folder, "disconnect-32.png"));
            DisconnectSmall = Load(Path.Combine(folder, "disconnect-16.png"));
            OfflineLarge = Load(Path.Combine(folder, "offline-32.png"));
            OfflineSmall = Load(Path.Combine(folder, "offline-16.png"));
            ConnectingLarge = Load(Path.Combine(folder, "connecting-32.png"));
            ConnectingSmall = Load(Path.Combine(folder, "connecting-16.png"));
            ConnectedLarge = Load(Path.Combine(folder, "connected-32.png"));
            ConnectedSmall = Load(Path.Combine(folder, "connected-16.png"));
            ListeningLarge = Load(Path.Combine(folder, "listening-32.png"));
            ListeningSmall = Load(Path.Combine(folder, "listening-16.png"));
            ReplaceLarge = Load(Path.Combine(folder, "replace-32.png"));
            ReplaceSmall = Load(Path.Combine(folder, "replace-16.png"));
        }

        public ImageSource ConnectLarge { get; }
        public ImageSource ConnectSmall { get; }
        public ImageSource DisconnectLarge { get; }
        public ImageSource DisconnectSmall { get; }
        public ImageSource OfflineLarge { get; }
        public ImageSource OfflineSmall { get; }
        public ImageSource ConnectingLarge { get; }
        public ImageSource ConnectingSmall { get; }
        public ImageSource ConnectedLarge { get; }
        public ImageSource ConnectedSmall { get; }
        public ImageSource ListeningLarge { get; }
        public ImageSource ListeningSmall { get; }
        public ImageSource ReplaceLarge { get; }
        public ImageSource ReplaceSmall { get; }

        public static ConnectionIcons Create() => new ConnectionIcons();

        private static ImageSource Load(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Ribbon icon is missing.", path);
            }

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
    }
}
