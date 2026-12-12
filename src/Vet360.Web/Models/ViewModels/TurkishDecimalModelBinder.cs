using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Vet360.Web.Models.ViewModels;

public sealed class TurkishDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueResult == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueResult);
        var text = valueResult.FirstValue?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        if (text.Contains(',') && text.Contains('.'))
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName,
                "Kilo için yalnızca bir ondalık ayırıcı kullanın.");
            return Task.CompletedTask;
        }

        var normalized = text.Replace(',', '.');
        if (decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var value))
        {
            bindingContext.Result = ModelBindingResult.Success(value);
            return Task.CompletedTask;
        }

        bindingContext.ModelState.TryAddModelError(
            bindingContext.ModelName,
            "Geçerli bir kilo değeri girin.");
        return Task.CompletedTask;
    }
}
