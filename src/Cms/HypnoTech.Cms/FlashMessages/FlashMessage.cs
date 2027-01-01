using System.Collections.Generic;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace HypnoTech.Cms.FlashMessages
{
    internal sealed class FlashMessage : IFlashMessage
    {
        internal const string TempDataKey = "HypnoTech.FlashMessages";

        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ITempDataDictionaryFactory _tempDataFactory;

        public FlashMessage(
            IHttpContextAccessor httpContextAccessor,
            ITempDataDictionaryFactory tempDataFactory)
        {
            _httpContextAccessor = httpContextAccessor;
            _tempDataFactory = tempDataFactory;
        }

        public void Confirmation(string message) => Add("success", null, message);

        public void Confirmation(string title, string message) => Add("success", title, message);

        public void Danger(string message) => Add("danger", null, message);

        public void Danger(string title, string message) => Add("danger", title, message);

        private void Add(string type, string title, string message)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null)
            {
                return;
            }

            var tempData = _tempDataFactory.GetTempData(httpContext);
            var messages = tempData.TryGetValue(TempDataKey, out var existing)
                ? JsonSerializer.Deserialize<List<FlashMessageModel>>(existing?.ToString() ?? string.Empty)
                : null;

            messages ??= new List<FlashMessageModel>();
            messages.Add(new FlashMessageModel(type, title, message));
            tempData[TempDataKey] = JsonSerializer.Serialize(messages);
        }
    }
}
