using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.EnvironmentInfo;

namespace Sonarr.Http.Frontend.Mappers
{
    public abstract class StaticResourceMapperBase : IMapHttpRequestsToDisk
    {
        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;
        private readonly StringComparison _caseSensitive;
        private readonly IContentTypeProvider _mimeTypeProvider;

        protected StaticResourceMapperBase(IDiskProvider diskProvider, Logger logger)
        {
            _diskProvider = diskProvider;
            _logger = logger;

            _mimeTypeProvider = new FileExtensionContentTypeProvider();
            _caseSensitive = RuntimeInfo.IsProduction ? DiskProviderBase.PathStringComparison : StringComparison.OrdinalIgnoreCase;
        }

        private static readonly (string Encoding, string Extension)[] PrecompressedVariants =
        {
            ("br", ".br"),
            ("gzip", ".gz")
        };

        protected abstract string FolderPath { get; }
        protected abstract string MapPath(string resourceUrl);

        // Mappers that transform file contents at runtime cannot serve the
        // precompressed sibling of the file on disk.
        protected virtual bool ServePrecompressed => true;

        public abstract bool CanHandle(string resourceUrl);

        public string Map(string resourceUrl)
        {
            var filePath = Path.GetFullPath(MapPath(resourceUrl));
            var parentPath = Path.GetFullPath(FolderPath) + Path.DirectorySeparatorChar;

            return filePath.StartsWith(parentPath) ? filePath : null;
        }

        public Task<IActionResult> GetResponse(HttpContext context, string resourceUrl)
        {
            var filePath = Map(resourceUrl);

            if (filePath == null)
            {
                return Task.FromResult<IActionResult>(null);
            }

            if (_diskProvider.FileExists(filePath, _caseSensitive))
            {
                if (!_mimeTypeProvider.TryGetContentType(filePath, out var contentType))
                {
                    contentType = "application/octet-stream";
                }

                var mediaType = new MediaTypeHeaderValue(contentType)
                {
                    Encoding = contentType == "text/plain" ? Encoding.UTF8 : null
                };

                if (ServePrecompressed)
                {
                    var precompressedPath = GetPrecompressedPath(context, filePath, out var contentEncoding);

                    if (precompressedPath != null)
                    {
                        context.Response.Headers.ContentEncoding = contentEncoding;
                        context.Response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);

                        return Task.FromResult<IActionResult>(new FileStreamResult(File.OpenRead(precompressedPath), mediaType));
                    }
                }

                return Task.FromResult<IActionResult>(new FileStreamResult(GetContentStream(context, filePath), mediaType));
            }

            _logger.Warn("File {0} not found", filePath);

            return Task.FromResult<IActionResult>(null);
        }

        protected virtual Stream GetContentStream(HttpContext context, string filePath)
        {
            return File.OpenRead(filePath);
        }

        private string GetPrecompressedPath(HttpContext context, string filePath, out string contentEncoding)
        {
            contentEncoding = null;

            var acceptEncoding = context.Request.Headers.AcceptEncoding.ToString();

            if (string.IsNullOrEmpty(acceptEncoding))
            {
                return null;
            }

            var acceptedEncodings = acceptEncoding
                .Split(',')
                .Select(e => e.Split(';')[0].Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var (encoding, extension) in PrecompressedVariants)
            {
                if (!acceptedEncodings.Contains(encoding))
                {
                    continue;
                }

                var candidate = filePath + extension;

                if (_diskProvider.FileExists(candidate, _caseSensitive))
                {
                    contentEncoding = encoding;
                    return candidate;
                }
            }

            return null;
        }
    }
}
