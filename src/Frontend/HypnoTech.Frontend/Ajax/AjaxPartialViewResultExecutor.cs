using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Formatting = Newtonsoft.Json.Formatting;

namespace HypnoTech.Frontend.Ajax
{
    public class AjaxPartialViewResultExecutor : IActionResultExecutor<AjaxPartialViewResult>
    {
        private static readonly string DefaultContentType = new MediaTypeHeaderValue("application/json")
        {
            Encoding = Encoding.UTF8
        }.ToString();

        private readonly ILogger _logger;
        private readonly IConfiguration _config;


        public AjaxPartialViewResultExecutor(IHttpResponseStreamWriterFactory writerFactory, ILogger<AjaxPartialViewResultExecutor> logger, IConfiguration config)
        {
            // Preserve the public constructor while ensuring response writes use only async APIs.
            _ = writerFactory ?? throw new ArgumentNullException(nameof(writerFactory));
            _config = config;
            _logger = logger;
        }

        public async Task ExecuteAsync(ActionContext context, AjaxPartialViewResult result)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            var response = context.HttpContext.Response;

            response.ContentType = DefaultContentType;

            if (result.StatusCode != null)
            {
                response.StatusCode = result.StatusCode.Value;
            }

            if (result.Metadata is { } metadata)
            {
                var payload = new { result.Html, result.Title, result.Script, metadata.Description, metadata.CanonicalUrl, metadata };
                _logger.AjaxPartialViewResultExecuting(payload);
                await System.Text.Json.JsonSerializer.SerializeAsync(response.Body, payload,
                    System.Text.Json.JsonSerializerOptions.Web, context.HttpContext.RequestAborted);
                return;
            }

            // Keep the old wire format and URL conventions for hosts that have not opted in.
            var canonicalUrl = $"{_config["CanonicalUrl"].TrimEnd('/')}{new Uri(context.HttpContext.Request.GetDisplayUrl()).PathAndQuery}".ToLowerInvariant();
            var anonyResult = new { result.Html, result.Title, result.Script, result.Description, canonicalUrl };

            _logger.AjaxPartialViewResultExecuting(anonyResult);
            var json = JsonConvert.SerializeObject(anonyResult, new JsonSerializerSettings
            {
                Formatting = Formatting.None,
                ContractResolver = new CamelCasePropertyNamesContractResolver(),
                NullValueHandling = NullValueHandling.Include
            });
            await response.WriteAsync(json, context.HttpContext.RequestAborted);
        }
    }
}
