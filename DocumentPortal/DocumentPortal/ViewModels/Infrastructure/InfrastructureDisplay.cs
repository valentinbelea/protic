using Microsoft.AspNetCore.Mvc.Localization;

namespace DocumentPortal.ViewModels.Infrastructure
{
    public static class InfrastructureDisplay
    {
        /// <summary>0 = ground floor, negative = basement.</summary>
        public static string Floor(int floor, IHtmlLocalizer localizer) => floor switch
        {
            0 => localizer["Ground floor"].Value,
            < 0 => string.Format(localizer["Basement {0}"].Value, -floor),
            _ => string.Format(localizer["Floor {0}"].Value, floor)
        };
    }
}
