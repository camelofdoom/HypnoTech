using System.IO;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Cms.Extensions;
using HypnoTech.Cms.Helpers;
using HypnoTech.Cms.Models;
using HypnoTech.Cms.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using SkiaSharp;

namespace HypnoTech.Cms.Services
{
    public class CmsImageUploadService : ICmsImageUploadService
    {
        private readonly string _basePath;

        public CmsImageUploadService(IConfiguration configuration)
        {
            _basePath = configuration.UploadPath();
        }

        public async Task<string> AddImageAsync(
            IFormFile file,
            string subdirectory,
            int maxHeight,
            int maxWidth,
            CancellationToken cancellationToken = default)
        {
            var result = await SaveAsync(file, subdirectory, maxHeight, maxWidth, false, cancellationToken);
            return result.Path;
        }

        public Task<UploadedImage> AddMeasuredImageAsync(IFormFile file, string subdirectory, int maxHeight,
            int maxWidth, CancellationToken cancellationToken = default) =>
            SaveAsync(file, subdirectory, maxHeight, maxWidth, true, cancellationToken);

        private async Task<UploadedImage> SaveAsync(IFormFile file, string subdirectory, int maxHeight,
            int maxWidth, bool measure, CancellationToken cancellationToken)
        {
            var directory = Path.Combine(_basePath, "Images", subdirectory);
            Directory.CreateDirectory(directory);
            var name = measure ? Path.GetFileName(file.FileName.Replace('\\', '/')) : file.FileName;
            var filePath = FileHelper.GetDeduplicatedPath(Path.Combine(directory, name));

            if (file.Length > 0)
            {
                await using var stream = new MemoryStream();
                await file.CopyToAsync(stream, cancellationToken);
                var bytes = stream.ToArray().Scale(maxWidth, maxHeight);
                await File.WriteAllBytesAsync(filePath, bytes, cancellationToken);
                if (measure)
                {
                    using var codec = SKCodec.Create(new MemoryStream(bytes));
                    return new($"/Images/{subdirectory}/{Path.GetFileName(filePath)}", codec?.Info.Width, codec?.Info.Height);
                }
            }

            return new($"/Images/{subdirectory}/{file.FileName.Replace("\\", "/")}");
        }

    }
}
