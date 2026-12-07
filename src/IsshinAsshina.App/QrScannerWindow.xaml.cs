using System.Windows;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using Window = System.Windows.Window;

namespace IsshinAsshina.App;

public partial class QrScannerWindow : Window
{
    private readonly CancellationTokenSource _captureCancellation = new();

    public QrScannerWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += (_, _) => _captureCancellation.Cancel();
    }

    public string? ScannedCode { get; private set; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await Task.Run(() => CaptureAndDecode(_captureCancellation.Token), _captureCancellation.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Impossible d'utiliser la caméra : {exception.Message}";
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) =>
        DialogResult = false;

    private void CaptureAndDecode(CancellationToken cancellationToken)
    {
        using var capture = new VideoCapture(0);
        if (!capture.IsOpened())
        {
            throw new InvalidOperationException(
                "Aucune caméra accessible. Vérifiez la connexion et les autorisations de confidentialité Windows.");
        }

        capture.Set(VideoCaptureProperties.FrameWidth, 640);
        capture.Set(VideoCaptureProperties.FrameHeight, 480);

        var reader = TicketQrCodeDecoder.CreateReader();
        using var frame = new Mat();
        var frameNumber = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (!capture.Read(frame) || frame.Empty())
            {
                Thread.Sleep(40);
                continue;
            }

            if (frameNumber++ % 3 == 0)
            {
                var preview = BitmapSourceConverter.ToBitmapSource(frame);
                preview.Freeze();
                Dispatcher.InvokeAsync(() => CameraPreview.Source = preview);
            }

            Cv2.ImEncode(".png", frame, out var imageBytes);
            var scannedCode = TicketQrCodeDecoder.Decode(reader, imageBytes);
            if (scannedCode is null)
            {
                continue;
            }

            Dispatcher.InvokeAsync(() =>
            {
                StatusText.Text = "QR code détecté, validation du billet…";
                ScannedCode = scannedCode;
                DialogResult = true;
            });
            return;
        }
    }
}
