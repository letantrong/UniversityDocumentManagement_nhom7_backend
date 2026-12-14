namespace Application.Interfaces
{
    public record StoredFileResult(
        string StoredFileName,
        string RelativePath,
        long FileSizeBytes,
        string Sha256Checksum,
        string ContentType
    );

    public interface IFileStorageService
    {
        Task<StoredFileResult> SaveFileAsync(Stream fileStream, string originalFileName, string contentType, string subFolder, CancellationToken ct = default);
        Task<Stream> GetFileStreamAsync(string relativePath, CancellationToken ct = default);
        Task DeleteFileAsync(string relativePath, CancellationToken ct = default);
    }
}