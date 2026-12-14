using System.IO.Compression;
using DataGateNetLens.Installer;
using Xunit;

namespace DataGateNetLens.Tests;

public sealed class DeploymentTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("netlens-setup-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Target_must_be_a_subfolder_of_program_files()
    {
        var programs = Path.Combine(_root, "Programs");
        var inside = Path.Combine(programs, "NetLens");

        Assert.Equal(inside, Deployment.ValidateTarget(inside + Path.DirectorySeparatorChar, programs));
        foreach (var wrong in new[] { "", "NetLens", programs, _root, programs + "Evil", Path.Combine(inside, "..", "..", "x") })
            Assert.Throws<InvalidOperationException>(() => Deployment.ValidateTarget(wrong, programs));
    }

    [Fact]
    public void Folder_with_foreign_files_is_refused()
    {
        var target = Write("Programs/Other/readme.txt", "x");

        Assert.Throws<InvalidOperationException>(() =>
            Deployment.ValidateTarget(Path.GetDirectoryName(target)!, Path.Combine(_root, "Programs")));
    }

    [Fact]
    public void Update_replaces_both_parts()
    {
        Write("target/App/old.dll", "old");
        var staged = Path.Combine(_root, "target", ".new");

        Deployment.Unpack(Zip(("App/new.dll", "new"), ("Service/data/db.gz", "db")), staged);
        Deployment.Swap(staged, Path.Combine(_root, "target"));

        Assert.Equal(["App", "Service"],
            Directory.GetDirectories(Path.Combine(_root, "target")).Select(Path.GetFileName).Order());
        Assert.False(File.Exists(Path.Combine(_root, "target", "App", "old.dll")));
        Assert.True(File.Exists(Path.Combine(_root, "target", "App", "new.dll")));
    }

    [Fact]
    public void Failed_swap_brings_the_old_files_back()
    {
        var old = Write("target/App/old.dll", "old");
        Write("staged/App/new.dll", "new");

        // There is no Service folder to move in, so the swap fails after App has already moved.
        Assert.ThrowsAny<IOException>(() =>
            Deployment.Swap(Path.Combine(_root, "staged"), Path.Combine(_root, "target")));

        Assert.True(File.Exists(old));
        Assert.False(File.Exists(Path.Combine(_root, "target", "App", "new.dll")));
    }

    [Fact]
    public void Package_cannot_write_outside_its_folder() =>
        Assert.Throws<InvalidDataException>(() =>
            Deployment.Unpack(Zip(("../evil.dll", "x")), Path.Combine(_root, "out")));

    private string Write(string relative, string text)
    {
        var path = Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private static MemoryStream Zip(params (string Name, string Text)[] entries)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(text);
            }
        }

        stream.Position = 0;
        return stream;
    }
}
