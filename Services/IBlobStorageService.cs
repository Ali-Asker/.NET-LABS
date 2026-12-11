namespace Assignment_1.Services
{
    public interface IBlobStorageService
    {
        /// <summary>
        /// Checks that an uploaded file is an accepted banner image.
        /// Returns an error message, or null when the file is valid.
        /// </summary>
        string? ValidateImage(IFormFile file);

        /// <summary>
        /// Uploads an image to Azure Blob Storage and returns its public URL.
        /// </summary>
        Task<string> UploadImageAsync(IFormFile file);

        /// <summary>
        /// Deletes a blob previously uploaded by this service. URLs that don't point
        /// to this app's container (or are empty) are ignored.
        /// </summary>
        Task DeleteAsync(string? blobUrl);
    }
}
