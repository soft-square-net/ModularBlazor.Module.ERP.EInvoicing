using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-einvoicing.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "EInvoicing", Layout = "default", RoutePrefixes = new[] { "erp-einvoicing" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.EInvoicing.Client" }, Styles = new[] { "erp-einvoicing.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("einvoicing", "E-invoicing", Icon = "receipt_long", Order = 54)]
[assembly: MenuLink("erp-einvoicing-submissions", "Documents sent to ETA", "erp-einvoicing/submissions", Parent = "einvoicing", Order = 0)]
[assembly: MenuLink("erp-einvoicing-settings", "E-invoicing settings", "erp-einvoicing/settings", Parent = "einvoicing", Order = 1)]
