using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace TEAMLY.Web.Services;

// Hides chat attachments from static files. MessagingController serves them after checking membership.
public sealed class PrivateUploads(IFileProvider files, string webRoot) : IFileProvider
{
    private readonly string privateRoot = Path.GetFullPath(Path.Combine(webRoot, "uploads", "messages")) + Path.DirectorySeparatorChar;

    // Compare the resolved path, because several request paths can reach the same file on Windows.
    public IFileInfo GetFileInfo(string subpath)
    {
        var file = files.GetFileInfo(subpath);
        return file.PhysicalPath is { } path &&
            Path.GetFullPath(path).StartsWith(privateRoot, StringComparison.OrdinalIgnoreCase)
                ? new NotFoundFileInfo(subpath) : file;
    }

    public IDirectoryContents GetDirectoryContents(string subpath) => files.GetDirectoryContents(subpath);
    public IChangeToken Watch(string filter) => files.Watch(filter);
}
