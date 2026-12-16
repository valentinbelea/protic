using System.Linq;
using DocumentPortal.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace DocumentPortal.Controllers
{
    /// <summary>
    /// Helpers for forms shown in modal dialogs: the form is loaded with fetch() and posted back with
    /// fetch(); without JavaScript the same form is served as a normal page.
    /// </summary>
    public abstract class AppControllerBase : Controller
    {
        public const string SuccessKey = "StatusSuccess";
        public const string ErrorKey = "StatusError";

        protected bool IsAjax => Request.Headers.XRequestedWith == "XMLHttpRequest";

        protected IStringLocalizer L =>
            HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();

        /// <summary>Form in a dialog (AJAX) or as a page (no JavaScript).</summary>
        protected IActionResult ModalForm(string partialView, object model)
        {
            if (IsAjax)
            {
                if (!ModelState.IsValid) Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
                return PartialView(partialView, model);
            }
            return View("ModalPage", new ModalPageModel(partialView, model));
        }

        /// <summary>Successful form post: the dialog closes and the page navigates to the URL.</summary>
        protected IActionResult ModalSuccess(string redirectUrl, string? messageKey = null)
        {
            if (messageKey != null) TempData[SuccessKey] = L[messageKey].Value;
            return IsAjax ? Json(new { redirect = redirectUrl }) : Redirect(redirectUrl);
        }

        /// <summary>
        /// Successful form post that does not reload the page: the dialog closes and the browser event
        /// is raised so the page refreshes its own content (see site.js). Without JavaScript: redirect.
        /// </summary>
        protected IActionResult ModalEvent(string eventName, string messageKey, string fallbackUrl)
        {
            var message = L[messageKey].Value;
            if (IsAjax) return Json(new { @event = eventName, message });
            TempData[SuccessKey] = message;
            return Redirect(fallbackUrl);
        }

        /// <summary>
        /// Result of a button (activate, delete...) posted with fetch() from a page that refreshes itself:
        /// JSON { event, message } or 409 { error }; without JavaScript, a redirect with a status message.
        /// </summary>
        protected IActionResult LiveResult(ServiceResult result, string eventName, string messageKey, string fallbackUrl)
        {
            if (result.Succeeded) return ModalEvent(eventName, messageKey, fallbackUrl);
            if (IsAjax && result.ErrorKind is ServiceErrorKind.Conflict or ServiceErrorKind.Validation
                || IsAjax && result.ErrorKind == ServiceErrorKind.Forbidden && result.MessageKey != ServiceResult.Forbidden().MessageKey)
            {
                Response.StatusCode = StatusCodes.Status409Conflict;
                return Json(new { error = Message(result) });
            }
            return ActionFailure(result, fallbackUrl);
        }

        /// <summary>Adds a service error to ModelState (field-level when the service names the field).</summary>
        protected void AddError(ServiceResult result, string? fieldPrefix = null)
        {
            var key = result.Field == null ? string.Empty
                : string.IsNullOrEmpty(fieldPrefix) ? result.Field : $"{fieldPrefix}.{result.Field}";
            ModelState.AddModelError(key, Message(result));
            foreach (var detail in result.Details) ModelState.AddModelError(string.Empty, Format(detail));
        }

        /// <summary>Localized message of a result, with its arguments (an argument may itself be a message to localize).</summary>
        protected string Message(ServiceResult result) =>
            Format(new ServiceMessage(result.MessageKey ?? "The operation failed.", result.Args));

        protected string Format(ServiceMessage message)
        {
            var text = L[message.Key].Value;
            if (message.Args.Length == 0) return text;
            var args = message.Args.Select(a => a is ServiceMessage m ? Format(m) : a).ToArray();
            return string.Format(System.Globalization.CultureInfo.CurrentCulture, text, args);
        }

        /// <summary>Failure of a non-form action (button): 404/403, or a message and redirect.</summary>
        protected IActionResult ActionFailure(ServiceResult result, string redirectUrl)
        {
            switch (result.ErrorKind)
            {
                case ServiceErrorKind.NotFound: return NotFound();
                case ServiceErrorKind.Forbidden when result.MessageKey == ServiceResult.Forbidden().MessageKey: return Forbid();
                default:
                    TempData[ErrorKey] = Message(result);
                    return Redirect(redirectUrl);
            }
        }

        /// <summary>404 / 403 for a failed form operation; null when the error should be shown in the form.</summary>
        protected IActionResult? FatalResult(ServiceResult result) => result.ErrorKind switch
        {
            ServiceErrorKind.NotFound => NotFound(),
            ServiceErrorKind.Forbidden when result.Field == null => Forbid(),
            _ => null
        };

        protected IActionResult Success(string redirectUrl, string messageKey)
        {
            TempData[SuccessKey] = L[messageKey].Value;
            return Redirect(redirectUrl);
        }
    }

    public sealed record ModalPageModel(string PartialView, object Model);
}
