using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using Musify.StreamingGateway.Authentication;
using Musify.StreamingGateway.Configuration;

namespace Musify.StreamingGateway.Middleware
{
    public sealed class TicketValidationMiddleware(
        RequestDelegate next,
        TicketValidator ticketValidator,
        IOptions<StreamTicketValidationOptions> options,
        ILogger<TicketValidationMiddleware> logger)
    {
        readonly StreamTicketValidationOptions _options = options.Value;

        public async Task InvokeAsync(HttpContext context)
        {
            var path = context.Request.Path;

            if (!path.StartsWithSegments(_options.MediaPathPrefix, out var remaining))
            {
                await next(context);
                return;
            }

            var token = context.Request.Query[_options.QueryParameterName].ToString();
            if (string.IsNullOrEmpty(token))
                token = context.Request.Headers[_options.HeaderName].ToString();

            var validation = await ticketValidator.ValidateTicketAsync(token);

            if (!validation.IsValid)
            {
                logger.LogWarning("Rejected media request {Path}: missing or invalid ticket", path);
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var prefix = validation.Prefix;
            var objectKey = remaining.Value?.TrimStart('/') ?? string.Empty;

            if (HasTraversalSegment(objectKey))
            {
                logger.LogWarning("Rejected media request {ObjectKey}: contains a path traversal segment", objectKey);
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            var prefixBoundary = prefix.EndsWith('/') ? prefix : prefix + "/";
            if (!string.Equals(objectKey, prefix, StringComparison.Ordinal)
                && !objectKey.StartsWith(prefixBoundary, StringComparison.Ordinal))
            {
                logger.LogWarning("Rejected media request {ObjectKey}: outside authorized prefix {Prefix}", objectKey, prefix);
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            var maxBytes = validation.MaxBytes;
            if (maxBytes != null && !TryClampRange(context, maxBytes.Value))
            {
                logger.LogInformation(
                    "Rejected media request {ObjectKey}: requested range starts beyond the {MaxBytes}-byte preview limit",
                    objectKey, maxBytes.Value);
                context.Response.StatusCode = StatusCodes.Status416RangeNotSatisfiable;
                context.Response.Headers[HeaderNames.ContentRange] = $"bytes */{maxBytes.Value}";
                return;
            }

            StripQueryParameter(context, _options.QueryParameterName);
            await next(context);
        }

        static bool TryClampRange(HttpContext context, long maxBytes)
        {
            var previewRange = $"bytes=0-{maxBytes - 1}";
            var rangeHeader = context.Request.Headers.Range;
            if (StringValues.IsNullOrEmpty(rangeHeader))
            {
                context.Request.Headers.Range = previewRange;
                return true;
            }

            var isValidRange = RangeHeaderValue.TryParse(rangeHeader.ToString(), out var range);
            if (isValidRange == false || range == null || range.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase) == false || range.Ranges.Count != 1)
            {
                context.Request.Headers.Range = previewRange;
                return true;
            }

            var requested = range.Ranges.Single();
            if (requested.From == null)
            {
                // A suffix range addresses the end of the object, which lies outside the preview window.
                context.Request.Headers.Range = previewRange;
                return true;
            }

            var start = requested.From.Value;
            if (start >= maxBytes)
                return false;

            var end = requested.To != null ? Math.Min(requested.To.Value, maxBytes - 1) : maxBytes - 1;
            context.Request.Headers.Range = $"bytes={start}-{end}";
            return true;
        }

        static bool HasTraversalSegment(string objectKey) =>
            objectKey.Split('/').Any(segment => segment == ".." || segment == ".");

        static void StripQueryParameter(HttpContext context, string name)
        {
            var remaining = context.Request.Query
                .Where(pair => !string.Equals(pair.Key, name, StringComparison.Ordinal))
                .SelectMany(pair => pair.Value.Select(value => new KeyValuePair<string, string?>(pair.Key, value)))
                .ToList();

            context.Request.QueryString = QueryString.Create(remaining);
        }
    }
}
