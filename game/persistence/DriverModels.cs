using System.IO.Compression;
using System.Text.Json;
using Godot;
using Microsoft.ML.OnnxRuntime;
using Racing.Game.Racing;

namespace Racing.Game.Persistence;

internal static class DriverModels
{
    private static readonly (string Name, int MaxBytes)[] Files =
        [("model.json", 16_384), ("observation.json", 32_768), ("policy.onnx", 32 * 1024 * 1024)];

    public static string PackagePath => ProjectSettings.GlobalizePath("user://driver-model.zip");

    public static string Status(PlayerProfile profile)
    {
        if (File.Exists(PackagePath)) return $"已导入 {profile.ImportedDriver ?? "车手模型"}";
        return "未导入模型";
    }

    public static bool TryImport(PlayerProfile profile, string source, out string status)
    {
        string stagedPath = PackagePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var staged = ZipFile.Open(stagedPath, ZipArchiveMode.Create))
            {
                foreach (var (name, maxBytes) in Files)
                {
                    using var file = File.OpenRead(Path.Combine(source, name));
                    CheckLength(file.Length, maxBytes);
                    using var entry = staged.CreateEntry(name, CompressionLevel.NoCompression).Open();
                    file.CopyTo(entry);
                }
            }
            using (Load(stagedPath)) { }
            File.Move(stagedPath, PackagePath, overwrite: true);
            string folder = Path.GetFileName(Path.TrimEndingDirectorySeparator(source));
            profile.ImportedDriver = string.IsNullOrWhiteSpace(folder) ? "车手模型" : folder.ReplaceLineEndings(" ");
            status = $"已导入 {profile.ImportedDriver}";
            return true;
        }
        catch (Exception error) when (IsPackageError(error))
        {
            GD.PushWarning($"导入车手模型失败（{error.Message}）");
            status = error is FileNotFoundException or DirectoryNotFoundException
                ? "请选择完整的模型导出文件夹。"
                : "无法导入此模型，请选择新版训练代码导出的模型。";
            return false;
        }
        finally
        {
            try { File.Delete(stagedPath); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"无法清理模型临时文件（{error.Message}）");
            }
        }
    }

    public static DriverModel Load(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var contents = new Dictionary<string, byte[]>();
        foreach (var (name, maxBytes) in Files)
        {
            var entry = archive.GetEntry(name) ?? throw new InvalidDataException($"Missing {name}");
            CheckLength(entry.Length, maxBytes);
            using var stream = entry.Open();
            var bytes = new byte[(int)entry.Length];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1) throw new InvalidDataException($"Invalid length for {name}");
            contents.Add(name, bytes);
        }
        return new DriverModel(contents["model.json"], contents["observation.json"], contents["policy.onnx"]);
    }

    public static bool IsPackageError(Exception error) => error is IOException or UnauthorizedAccessException
        or InvalidDataException or JsonException or OnnxRuntimeException or KeyNotFoundException
        or InvalidOperationException or FormatException or OverflowException
        or IndexOutOfRangeException or ArgumentException or TypeInitializationException or DllNotFoundException;

    private static void CheckLength(long length, int maxBytes)
    {
        if (length < 1 || length > maxBytes) throw new InvalidDataException("Unexpected model package file size");
    }
}
