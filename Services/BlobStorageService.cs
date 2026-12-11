using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace Assignment_1.Services
{
    public class BlobStorageService : IBlobStorageService
    {
        private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

        // Accepted banner image types and the Content-Type each blob is served with.
        private static readonly Dictionary<string, string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".gif"] = "image/gif",
            [".webp"] = "image/webp"
        };

        private readonly BlobContainerClient? _container;
        private bool _containerReady;

        public BlobStorageService(IConfiguration configuration)
        {
            // The connection string is kept out of source control: User Secrets locally,
            // App Service "Connection strings" on Azure.
            var connectionString = configuration.GetConnectionString("AzureBlobStorage");
            var containerName = configuration["AzureBlobStorage:ContainerName"] ?? "event-banners";

            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                _container = new BlobContainerClient(connectionString, containerName);
            }
        }

        public string? ValidateImage(IFormFile file)
        {
            if (!AllowedImageTypes.ContainsKey(Path.GetExtension(file.FileName)))
            {
                return "The banner must be a .jpg, .jpeg, .png, .gif or .webp image.";
            }

            if (file.Length == 0)
            {
                return "The banner image file is empty.";
            }

            if (file.Length > MaxFileSizeBytes)
            {
                return "The banner image must be 5 MB or smaller.";
            }

            return null;
        }

        public async Task<string> UploadImageAsync(IFormFile file)
        {
            var container = await GetContainerAsync();

            // Use a random blob name so uploads never overwrite each other.
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            var blob = container.GetBlobClient($"{Guid.NewGuid():N}{extension}");

            await using var stream = file.OpenReadStream();
            await blob.UploadAsync(stream, new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = AllowedImageTypes[extension] }
            });

            return blob.Uri.ToString();
        }

        public async Task DeleteAsync(string? blobUrl)
        {
            if (_container == null || !Uri.TryCreate(blobUrl, UriKind.Absolute, out var uri))
            {
                return;
            }

            // Only delete blobs that live in this app's container.
            var blobUri = new BlobUriBuilder(uri);
            if (!string.Equals(uri.Host, _container.Uri.Host, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(blobUri.BlobContainerName, _container.Name, StringComparison.Ordinal) ||
                string.IsNullOrEmpty(blobUri.BlobName))
            {
                return;
            }

            await _container.GetBlobClient(blobUri.BlobName).DeleteIfExistsAsync();
        }

        private async Task<BlobContainerClient> GetContainerAsync()
        {
            if (_container == null)
            {
                throw new InvalidOperationException(
                    "Banner uploads are not configured. Set the 'AzureBlobStorage' connection string.");
            }

            if (!_containerReady)
            {
                try
                {
                    // Blob-level anonymous read access lets the banner URL be used directly in an <img> tag
                    // (anyone can read a blob by its URL, but nobody can list the container's contents).
                    await _container.CreateIfNotExistsAsync(PublicAccessType.Blob);

                    // If the container already existed as private (e.g. created in the portal), make it public.
                    var properties = await _container.GetPropertiesAsync();
                    if (properties.Value.PublicAccess == PublicAccessType.None)
                    {
                        await _container.SetAccessPolicyAsync(PublicAccessType.Blob);
                    }
                }
                catch (RequestFailedException ex) when (ex.ErrorCode == "PublicAccessNotPermitted")
                {
                    throw new InvalidOperationException(
                        "The storage account does not allow public access. In the Azure portal, open the storage account > " +
                        "Settings > Configuration, set 'Allow Blob anonymous access' to Enabled and save.", ex);
                }

                _containerReady = true;
            }

            return _container;
        }
    }
}
