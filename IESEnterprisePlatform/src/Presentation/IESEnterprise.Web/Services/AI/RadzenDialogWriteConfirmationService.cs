using Radzen;
using IESEnterprise.Web.Components.Pages.Ai;
using IESEnterprise.Platform.AiFramework.Services.Ai;


namespace IESEnterprise.Web.Services.Ai;

public sealed class RadzenDialogWriteConfirmationService(DialogService dialogService) : IAiWriteConfirmationService
{
    public async Task<bool> ConfirmAsync(AiPendingAction action, CancellationToken ct)
    {
        var result = await dialogService.OpenAsync<AiActionConfirmDialog>(
            "Confirm Action",
            new Dictionary<string, object?> { { "Action", action } },
            new DialogOptions { Width = "480px", CloseDialogOnEsc = true });
        
        // OpenAsync<T> returns whatever Close(...) was called with, boxed as
        // object; Radzen returns null if the dialog is dismissed via the X
        // button/backdrop rather than either button — treat that as a
        // rejection, never as an implicit approval.
        return result is true;
    }
}