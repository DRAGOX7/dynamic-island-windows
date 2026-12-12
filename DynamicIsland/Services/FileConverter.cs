using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Converts pictures, sound and video with the codecs built into Windows. The result goes next to the
    /// original under a new name; the original is never changed or overwritten.
    /// </summary>
    public static class FileConverter
    {
        static readonly string[] Images = { ".png", ".jpg", ".jpeg", ".jfif", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".heif", ".avif" };
        static readonly string[] Audio = { ".mp3", ".m4a", ".aac", ".wav", ".flac", ".wma" };
        static readonly string[] Video = { ".mp4", ".m4v", ".mov", ".avi", ".wmv", ".mkv", ".webm" };

        public const string SmallJpg = "Small JPG";
        const int SmallSide = 1600;

        static bool Is(string[] kinds, string path) => kinds.Contains(Path.GetExtension(path).ToLowerInvariant());

        /// <summary>What this file can become. Empty when there is nothing to offer.</summary>
        public static string[] TargetsFor(string path)
        {
            string ext = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            string[] all = Is(Images, path) ? new[] { "PNG", "JPG", SmallJpg }
                         : Is(Audio, path) ? new[] { "MP3", "M4A", "WAV" }
                         : Is(Video, path) ? new[] { "MP4", "MP3" } : Array.Empty<string>();
            return all.Where(t => t != ext && !(t == "JPG" && ext is "JPEG" or "JFIF")).ToArray();
        }

        /// <summary>A name that is not taken: "photo.jpg", "photo (2).jpg" and so on.</summary>
        static string FreePath(string source, string ext, string suffix = "")
        {
            string dir = Path.GetDirectoryName(source), name = Path.GetFileNameWithoutExtension(source) + suffix;
            string p = Path.Combine(dir, name + ext);
            for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, $"{name} ({i}){ext}");
            return p;
        }

        public static async Task<string> ConvertAsync(string path, string target, IProgress<double> progress, CancellationToken ct)
        {
            bool image = Is(Images, path);
            string ext = target == SmallJpg ? ".jpg" : "." + target.ToLowerInvariant();
            string final = FreePath(path, ext, target == SmallJpg ? " small" : "");
            // Work under a temporary name, so a half-finished file never looks like a finished one.
            string temp = Path.Combine(Path.GetDirectoryName(path), "~" + Guid.NewGuid().ToString("N")[..8] + ext);
            try
            {
                if (image) await ConvertImage(path, temp, target, ct);
                else await ConvertMedia(path, temp, target, progress, ct);
                File.Move(temp, final); // fails rather than overwrites if the name was taken meanwhile
                return final;
            }
            catch (UnauthorizedAccessException) { throw new InvalidOperationException("This folder does not allow new files"); }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
        }

        static async Task ConvertImage(string path, string temp, string target, CancellationToken ct)
        {
            using var input = File.OpenRead(path).AsRandomAccessStream();
            BitmapDecoder dec;
            try { dec = await BitmapDecoder.CreateAsync(input); }
            catch { throw new InvalidOperationException("Windows has no codec for this picture"); }

            // Phone photos are stored sideways with a "turn me" note, so use the turned size and pixels.
            uint w = dec.OrientedPixelWidth, h = dec.OrientedPixelHeight;
            double k = target == SmallJpg ? Math.Min(1, SmallSide / (double)Math.Max(w, h)) : 1;
            var tr = new BitmapTransform { InterpolationMode = BitmapInterpolationMode.Fant,
                ScaledWidth = Math.Max(1, (uint)Math.Round(dec.PixelWidth * k)), ScaledHeight = Math.Max(1, (uint)Math.Round(dec.PixelHeight * k)) };
            bool turned = dec.PixelWidth != w;
            uint outW = turned ? tr.ScaledHeight : tr.ScaledWidth, outH = turned ? tr.ScaledWidth : tr.ScaledHeight;
            var data = await dec.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, tr,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb);
            var px = data.DetachPixelData();
            ct.ThrowIfCancellationRequested();

            bool jpg = target != "PNG";
            if (jpg) await Task.Run(() => // JPG has no transparency: put clear areas on white, not black
            {
                for (int i = 0; i < px.Length; i += 4)
                {
                    int a = px[i + 3];
                    if (a == 255) continue;
                    for (int c = 0; c < 3; c++) px[i + c] = (byte)((px[i + c] * a + 255 * (255 - a)) / 255);
                    px[i + 3] = 255;
                }
            }, ct);

            using var file = File.Create(temp);
            using var output = file.AsRandomAccessStream();
            BitmapEncoder enc;
            if (jpg)
            {
                var opts = new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue(target == SmallJpg ? 0.82 : 0.92, Windows.Foundation.PropertyType.Single) } };
                enc = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output, opts);
            }
            else enc = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
            enc.SetPixelData(BitmapPixelFormat.Bgra8, jpg ? BitmapAlphaMode.Ignore : BitmapAlphaMode.Straight, outW, outH, 96, 96, px);
            await enc.FlushAsync();
        }

        static async Task ConvertMedia(string path, string temp, string target, IProgress<double> progress, CancellationToken ct)
        {
            var profile = target switch
            {
                "MP3" => MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High),
                "M4A" => MediaEncodingProfile.CreateM4a(AudioEncodingQuality.High),
                "WAV" => MediaEncodingProfile.CreateWav(AudioEncodingQuality.High),
                _ => MediaEncodingProfile.CreateMp4(VideoEncodingQuality.Auto),
            };
            var source = await StorageFile.GetFileFromPathAsync(path);
            var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(temp));
            var dest = await folder.CreateFileAsync(Path.GetFileName(temp), CreationCollisionOption.FailIfExists);
            var prep = await new MediaTranscoder().PrepareFileTranscodeAsync(source, dest, profile);
            if (!prep.CanTranscode)
                throw new InvalidOperationException(prep.FailureReason == TranscodeFailureReason.CodecNotFound ? "Windows has no codec for this file" : "This file can't be converted");
            await prep.TranscodeAsync().AsTask(ct, progress);
        }
    }
}
