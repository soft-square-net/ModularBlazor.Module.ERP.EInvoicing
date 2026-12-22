namespace ModularBlazor.Module.ERP.EInvoicing.UseCases;

public static class EInvoicingPermissions
{
    public const string SettingsRead = "erp-einvoicing.settings.read";
    public const string SettingsWrite = "erp-einvoicing.settings.write";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(SettingsRead, "View a company's e-invoicing settings (never the secrets)"),
        new(SettingsWrite, "Change a company's e-invoicing settings, ETA credentials and signing certificate") { BlockedWhileActing = true }
    ];
}
