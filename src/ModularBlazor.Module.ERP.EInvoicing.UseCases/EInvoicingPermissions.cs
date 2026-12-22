namespace ModularBlazor.Module.ERP.EInvoicing.UseCases;

public static class EInvoicingPermissions
{
    public const string SettingsRead = "erp-einvoicing.settings.read";
    public const string SettingsWrite = "erp-einvoicing.settings.write";
    public const string DocumentsRead = "erp-einvoicing.documents.read";
    public const string SubmissionsRead = "erp-einvoicing.submissions.read";
    public const string SubmissionsWrite = "erp-einvoicing.submissions.write";
    public const string SubmissionsCancel = "erp-einvoicing.submissions.cancel";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(SettingsRead, "View a company's e-invoicing settings (never the secrets)"),
        new(SettingsWrite, "Change a company's e-invoicing settings, ETA credentials and signing certificate") { BlockedWhileActing = true },
        new(DocumentsRead, "View the posted invoices and credit notes this module will send to the tax authority"),
        new(SubmissionsRead, "View where each document stands with the tax authority"),
        new(SubmissionsWrite, "Send the waiting documents to the tax authority now") { BlockedWhileActing = true },
        new(SubmissionsCancel, "Cancel a document the tax authority accepted (within 72 hours)") { BlockedWhileActing = true }
    ];
}
