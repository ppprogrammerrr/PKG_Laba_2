using Microsoft.Win32;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace _2._Image_Loading;

public partial class MainWindow : Window
{
    private string? selectedPath;
    private ZipArchive? archive;
    private DirectoryInfo? directory;
    private string searchCriteria = "Name";
    bool dataLoaded = false;

    public MainWindow()
    {
        InitializeComponent();
        ShowSelectionDialog();
        //HideButtons();
    }

    

    private void ShowSelectionDialog()
    {
        MessageBoxResult result = MessageBox.Show("Folder (yes) or zip (no)?", "choose", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

        if (result == MessageBoxResult.Yes)
            SelectFolder();
        else if (result == MessageBoxResult.No)
            SelectZipFile();
        else
            Application.Current.Shutdown();
    }

    private void SelectFolder()
    {
        OpenFolderDialog dialog = new OpenFolderDialog();
        dialog.Title = "Select a folder";

        bool? result = dialog.ShowDialog();
        if (result == true)
        {
            selectedPath = dialog.FolderName;
            if (selectedPath != null && selectedPath != "")
            {
                directory = new DirectoryInfo(selectedPath);
                LoadImagesFromFolder();
            }
        }
        else
        {
            ShowSelectionDialog();  //or close
        }
    }

    private void SelectZipFile()
    {
        OpenFileDialog dialog = new OpenFileDialog();
        dialog.Title = "Select a zip";
        dialog.Filter = "ZIP files (*.zip)|*.zip";
        dialog.CheckFileExists = true;

        bool? result = dialog.ShowDialog();
        if (result == true)
        {
            selectedPath = dialog.FileName;
            archive = ZipFile.OpenRead(selectedPath);
            LoadImagesFromZip();
        }
        else
        {
            ShowSelectionDialog();
        }
    }

    private void LoadImagesFromFolder()
    {
        if (directory == null) return;  //just in case, but shouldn't happen

        FileInfo[] imageFiles = directory.GetFiles("*.*")
            .Where(file => IsImageFile(file.Extension))
            .ToArray();

        if (imageFiles.Length == 0)
        {
            MessageBox.Show("No images in folder", ":(",
                          MessageBoxButton.OK, MessageBoxImage.Information);
            ShowSelectionDialog();
            return;
        }

        LoadImage(imageFiles[0].FullName);

        foreach (FileInfo file in imageFiles)
        {
            AddImageToPanel(file.FullName, file.Name);
        }
    }

    private void LoadImagesFromZip()
    {
        if (archive == null) return;

        ZipArchiveEntry[] imageEntries = archive.Entries
            .Where(entry => !string.IsNullOrEmpty(entry.Name) && IsImageFile(Path.GetExtension(entry.Name)))
            .ToArray();

        if (imageEntries.Length == 0)
        {
            MessageBox.Show("No images in zip", ":(", MessageBoxButton.OK, MessageBoxImage.Information);
            archive.Dispose();
            ShowSelectionDialog();
            return;
        }

        LoadImageFromZipEntry(imageEntries[0]);

        foreach (ZipArchiveEntry entry in imageEntries)
        {
            AddImageToPanel(entry.FullName, entry.Name, isZipEntry: true);
        }
    }

    private void LoadImage(string imagePath)
    {
        BitmapImage bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri(imagePath);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;  //wpf can load "lazily", whatever that means
        bitmap.EndInit();
        bitmap.Freeze();    //prevents change for miltithreading, hopefully makes things faster

        display.Source = bitmap;
        UpdateImageInfo(imagePath, bitmap);
    }

    private void LoadImageFromZipEntry(ZipArchiveEntry entry)
    {
        using (Stream stream = entry.Open())
        using (MemoryStream memoryStream = new MemoryStream())  //fixes images not loading, something something streams closing
        {
            stream.CopyTo(memoryStream);
            memoryStream.Position = 0;

            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = memoryStream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            display.Source = bitmap;
            UpdateImageInfo(entry.Name, bitmap);
        }
    }


    private void UpdateImageInfo(string filePath, BitmapImage bitmap)
    {
        fileNameText.Text = $"File: {System.IO.Path.GetFileName(filePath)}";
        imageSizeText.Text = $"Size: {bitmap.PixelWidth} x {bitmap.PixelHeight} pixels";
        extensionText.Text = $"Extension: {System.IO.Path.GetExtension(filePath)}";

        int bitsPerPixel = bitmap.Format.BitsPerPixel;
        colorDepthText.Text = $"Color Depth: {bitsPerPixel} bits per pixel";

        string compressionInfo = GetCompressionInfo(System.IO.Path.GetExtension(filePath).ToLower());

        string extension = System.IO.Path.GetExtension(filePath).ToLower();
        string[] compressibleFormats = { ".jpg", ".jpeg", ".tiff", ".tif", ".webp" };

        if (compressibleFormats.Contains(extension))
        {
            long fileSize = 0;
            if (archive != null)
            {
                // zip entries are doubly compressed
                ZipArchiveEntry? entry = archive.Entries.FirstOrDefault(en => en.FullName == filePath || en.Name == System.IO.Path.GetFileName(filePath));
                if (entry != null)
                {
                    using (Stream stream = entry.Open())
                    using (MemoryStream memoryStream = new MemoryStream())
                    {
                        stream.CopyTo(memoryStream);
                        fileSize = memoryStream.Length; // actual un-zipped size
                    }
                }
            }
            else
            {
                FileInfo fileInfo = new FileInfo(filePath);
                fileSize = fileInfo.Length;
            }

            if (fileSize > 0)
            {
                long uncompressedSize = bitmap.PixelWidth * bitmap.PixelHeight * (bitsPerPixel / 8);
                double compressionRatio = (double)uncompressedSize / fileSize;
                compressionInfo += $" ({compressionRatio:F1}:1)";
            }
        }

        compressionText.Text = $"Compression: {compressionInfo}";
        dpiText.Text = $"DPI: {Math.Round(bitmap.DpiX)} x {Math.Round(bitmap.DpiY)}";
    }

    private string GetCompressionInfo(string extension)
    {
        return extension switch
        {
            ".jpg" or ".jpeg" => "JPEG Compression (about 10:1)",
            ".png" => "PNG (none)",
            ".gif" => "GIF (none)",
            ".tiff" or ".tif" => "TIF(F) (LZW, ZIP or none)",
            ".bmp" => "BMP (none)",
            ".webp" => "WEBP (none or \"lossy\")",
            _ => "how?"
        };
    }

    private void AddImageToPanel(string imagePath, string displayName, bool isZipEntry = false)
    {
        Button button = new Button
        {
            Content = displayName,
            Margin = new Thickness(5),
            Padding = new Thickness(10),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Tag = new ImageInfo
            {
                FilePath = imagePath,
                Name = displayName,
                Extension = displayName.Substring(Math.Max(displayName.Length - 3, 0)),
                IsZipEntry = isZipEntry
            }
        };
        

        if (isZipEntry)
        {
            button.Click += (s, e) =>   //sender and eventargs
            {
                ZipArchiveEntry? entry = archive?.Entries.FirstOrDefault((en) => en.FullName == imagePath);
                if (entry != null)      //theoretically pointless, just in case
                    LoadImageFromZipEntry(entry);
            };
        }
        else
        {
            button.Click += (s, e) => LoadImage(imagePath);
        }

        table.Children.Add(button);
    }

   

    private bool IsImageFile(string extension)
    {
        string[] imageExtensions = new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff", ".ico", ".webp" };
        return imageExtensions.Contains(extension.ToLowerInvariant());
    }

    protected override void OnClosed(EventArgs e)
    {
        archive?.Dispose();
        base.OnClosed(e);
    }

    private void ResetSearchButtons()   
    {
        foreach (MenuItem m in searchMenuButton.Items)
        {
            m.Background = new SolidColorBrush(Color.FromRgb(255, 255, 255));
        }
    }

    private void ChangeSearchCriteria(object sender, RoutedEventArgs args)
    {
        if (sender is MenuItem s)
        {
            ResetSearchButtons();
            s.Background = new SolidColorBrush(Color.FromRgb(103, 190, 217));
            string name = s.Header.ToString();
            switch (name)   //enum better >:(
            {
                case ("Name"):
                    searchCriteria = "Name";
                    break;
                case ("Size"):
                    searchCriteria = "Size";
                    break;
                case ("Extension"):
                    searchCriteria = "Extension";
                    break;
                case ("Color Depth"):
                    searchCriteria = "Color Depth";
                    break;
            }
            return;
        }
        else
            return;
    }

    void ShowButtons()
    {
        foreach (Button item in table.Children)
        {
            item.Visibility = Visibility.Visible;
        }
    }

    void HideButtons()
    {
        foreach (Button item in table.Children)
        {
            item.Visibility = Visibility.Collapsed;
        }
    }

    private async void Search(object sender, RoutedEventArgs args)
    {
        string? value = searchTextBox?.Text;
        if (value == null || value == "")
        {
            ShowButtons();
            return;
        }

        if ((searchCriteria == "Size" || searchCriteria == "Color Depth") && !dataLoaded)
        {
            searchTextBox.Text = "Loading...";
            await LoadAllImageDataAsync();
            dataLoaded = true;
            searchTextBox.Text = value;
        }

        ShowButtons();
        foreach (Button b in table.Children)
        {
            if (b.Tag is ImageInfo info)
                switch (searchCriteria)
                {
                    case ("Name"):
                        if (!info.Name.Contains(value))
                            b.Visibility = Visibility.Collapsed;
                        break;
                    case ("Size"):
                        if (info.Width + "x" + info.Height != value)
                            b.Visibility = Visibility.Collapsed;
                        break;
                    case ("Extension"):
                        if (info.Extension != value)
                            b.Visibility = Visibility.Collapsed;
                        break;
                    case ("Color Depth"):
                        if (info.ColorDepth != Convert.ToInt32(value))
                            b.Visibility = Visibility.Collapsed;
                        break;
                }
        }
    }

    private async Task LoadAllImageDataAsync()
    {
        foreach (Button button in table.Children)
        {
            if (button.Tag is ImageInfo info)
            {
                if (info.IsZipEntry)
                {
                    await Task.Run(() => LoadImageDataZip(info));
                }
                else
                {
                    await Task.Run(() => LoadImageDataFile(info));
                }
            }
        }
    }

    private void LoadImageDataFile(ImageInfo info)
    {
        BitmapImage bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri(info.FilePath);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        bitmap.Freeze();

        info.Width = bitmap.PixelWidth;
        info.Height = bitmap.PixelHeight;
        info.ColorDepth = bitmap.Format.BitsPerPixel;
        info.DpiX = bitmap.DpiX;
        info.DpiY = bitmap.DpiY;
    }

    private void LoadImageDataZip(ImageInfo info)
    {
        ZipArchiveEntry? entry = archive?.Entries.FirstOrDefault(en => en.FullName == info.FilePath);
        if (entry != null)
        {
            using (Stream stream = entry.Open())
            using (MemoryStream memoryStream = new MemoryStream())
            {
                stream.CopyTo(memoryStream);
                memoryStream.Position = 0;

                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = memoryStream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();

                info.Width = bitmap.PixelWidth;
                info.Height = bitmap.PixelHeight;
                info.ColorDepth = bitmap.Format.BitsPerPixel;
                info.DpiX = bitmap.DpiX;
                info.DpiY = bitmap.DpiY;
            }
        }
    }

}

public class ImageInfo
{
    public string FilePath { get; set; }
    public string Name { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int ColorDepth { get; set; }
    public string Extension { get; set; }
    public bool IsZipEntry { get; set; }
    public double DpiX { get; set; }
    public double DpiY { get; set; }
}