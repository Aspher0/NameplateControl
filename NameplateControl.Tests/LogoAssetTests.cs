using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.Loader;
using Xunit;

namespace NameplateControl.Tests;

public class LogoAssetTests
{
    [Fact]
    public void DevAndWindowIconsUseTheSameTransparentPng()
    {
        ShortcutAssemblyTests.WithNoireLib(lib =>
        {
            string output = Path.GetDirectoryName(lib.Location)!;
            var context = AssemblyLoadContext.GetLoadContext(lib)!;
            var plugin = context.LoadFromAssemblyPath(Path.Combine(output, "NameplateControl.dll"));
            using var embedded = plugin.GetManifestResourceStream("NameplateControl.Logo.png");
            Assert.NotNull(embedded);
            using var buffer = new MemoryStream();
            embedded.CopyTo(buffer);
            byte[] png = buffer.ToArray();
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
            Assert.Equal(512, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)));
            Assert.Equal(512, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
            Assert.Equal(6, png[25]);

            if (!string.Equals(Path.GetFileName(output), "Release", StringComparison.OrdinalIgnoreCase)) return;
            Assert.Equal(png, File.ReadAllBytes(Path.Combine(output, "images", "icon.png")));
            using var zip = ZipFile.OpenRead(Path.Combine(output, "NameplateControl", "latest.zip"));
            var icon = Assert.Single(zip.Entries, entry => entry.FullName.Replace('\\', '/').Equals("images/icon.png", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("images/icon.png", icon.FullName);
            using var packaged = icon.Open();
            using var copy = new MemoryStream();
            packaged.CopyTo(copy);
            Assert.Equal(png, copy.ToArray());
            Assert.DoesNotContain(zip.Entries, entry => Path.GetExtension(entry.FullName) is ".pdb" or ".ini" or ".log" ||
                entry.FullName.Contains("NameplateControl.Tests", StringComparison.OrdinalIgnoreCase));
        });
    }
}