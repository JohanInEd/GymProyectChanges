using System.Globalization;
using System.Net;
using System.Text;

namespace GymSaaS.Application.Email;

public sealed record RenderedEmail(string Subject, string HtmlBody, string TextBody);

/// <summary>
/// Plantillas transaccionales HTML + texto plano de Gym Assist.
/// <para>
/// Diseñadas con tablas <c>role="presentation"</c>, estilos inline compatibles con Gmail, Outlook y Apple Mail,
/// soporte progresivo de modo oscuro, sin dependencias de imágenes o SVG externos, y codificación HTML estricta
/// de cada valor dinámico. Por seguridad ninguna plantilla recibe ni incluye contraseñas en texto plano.
/// </para>
/// </summary>
public static class GymEmailTemplates
{
    private const string BrandName = "Gym Assist";
    private const string BrandSuite = "MANAGEMENT SUITE";
    private const string BrandTagline = "Tu gimnasio, organizado y siempre bajo control.";
    private const string FontStack = "-apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif";
    private const string MonoFontStack = "'Courier New', Courier, monospace";

    private const string HomeUrl = "https://gymassist.online";
    private const string AppUrl = "https://gymassist.online/app";
    private const string TermsUrl = "https://gymassist.online/terminos";
    private const string PrivacyUrl = "https://gymassist.online/privacidad";

    public static RenderedEmail BuildGymWelcomeVerification(
        string gymName,
        string ownerName,
        string gymCode,
        string verificationUrl,
        string dashboardUrl,
        string? gymCity = null)
    {
        var cleanGymName = CleanSingleLine(gymName, "Tu gimnasio");
        var cleanOwnerName = CleanSingleLine(ownerName, "propietario");
        var cleanGymCode = CleanSingleLine(gymCode, "0000");
        var cleanGymCity = CleanOptionalSingleLine(gymCity);
        var cleanVerifyUrl = NormalizeUrl(verificationUrl, AppUrl);
        var cleanDashboardUrl = NormalizeUrl(dashboardUrl, AppUrl);

        var subject = $"Verifica tu correo - {BrandName} · {cleanGymName}";
        var preheader =
            $"¡Hola, {cleanOwnerName}! Confirma tu correo para activar {cleanGymName}. " +
            $"El código de ingreso para tus miembros es {cleanGymCode}.";

        var encOwner = Encode(cleanOwnerName);
        var encGym = Encode(cleanGymName);
        var encCode = Encode(cleanGymCode);
        var encVerifyUrl = Encode(cleanVerifyUrl);
        var encDashboardUrl = Encode(cleanDashboardUrl);

        var gymCardHtml = BuildGymIdentityCardHtml(
            cleanGymName,
            cleanGymCity,
            roleBadgeText: null,
            gymCode: cleanGymCode,
            codeHelperHtml:
                "Publícalo en recepción o compártelo con tus afiliados. Ellos ingresan estos 4 números en la pestaña " +
                "<strong style=\"color: #0f172a;\">Miembro</strong> para consultar su membresía, pagos, rutinas y progreso.");

        var bodyHtml = new StringBuilder()
            .Append($"""
                <p style="margin: 0 0 16px 0; color: #334155; font-family: {FontStack}; font-size: 15px; line-height: 1.65;" class="ga-body">
                  ¡Te damos la bienvenida a <strong style="color: #0f172a;" class="ga-heading">{BrandName}</strong>! Tu espacio de gestión para <strong style="color: #0f172a;" class="ga-heading">{encGym}</strong> ya fue creado. Solo falta confirmar tu dirección de correo electrónico para dejar tu cuenta verificada.
                </p>
                """)
            .Append(gymCardHtml)
            .Append(BuildPrimaryButtonHtml("Confirmar mi correo electrónico", encVerifyUrl))
            .Append($"""
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 0 0 24px 0;">
                  <tr>
                    <td class="ga-subcard" bgcolor="#f8fafc" style="background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 12px; padding: 18px 20px;">
                      <div style="color: #059669; font-family: {FontStack}; font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.16em; line-height: 1.4;">
                        ACCESO DIRECTO AL SISTEMA
                      </div>
                      <p style="margin: 6px 0 10px 0; color: #334155; font-family: {FontStack}; font-size: 14px; line-height: 1.6;" class="ga-body">
                        Guarda este enlace permanente para entrar a tu panel administrativo cuando quieras. Como propietario o parte del personal, ingresas directamente con tu correo y contraseña:
                      </p>
                      <a href="{encDashboardUrl}" target="_blank" rel="noopener noreferrer" style="color: #059669; font-family: {FontStack}; font-size: 14px; font-weight: 700; text-decoration: underline; word-break: break-all;">{encDashboardUrl}</a>
                    </td>
                  </tr>
                </table>
                <div style="margin: 0 0 10px 0; color: #0f172a; font-family: {FontStack}; font-size: 14px; font-weight: 700; line-height: 1.4;" class="ga-heading">
                  Tus próximos pasos recomendados:
                </div>
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 0 0 8px 0;">
                  {BuildStepRowHtml("1", "Confirma tu correo con el botón verde superior (el enlace de verificación es válido por 3 días).")}
                  {BuildStepRowHtml("2", $"Entra a tu panel en <strong style=\"color: #0f172a;\" class=\"ga-heading\">{encDashboardUrl}</strong> para configurar tus planes, horarios y equipo.")}
                  {BuildStepRowHtml("3", $"Deja visible el código <strong style=\"color: #064e3b;\">{encCode}</strong> en recepción para que tus miembros accedan desde la pestaña Miembro.")}
                </table>
                """)
            .Append(BuildFallbackLinkHtml("¿El botón de confirmación no abre? Copia y pega este enlace en tu navegador:", encVerifyUrl))
            .ToString();

        var html = WrapDocumentHtml(
            subject: subject,
            preheader: preheader,
            eyebrow: "BIENVENIDO A GYM ASSIST",
            headingHtml: $"¡Hola, {encOwner}! Tu gimnasio ya está listo",
            innerContentHtml: bodyHtml);

        var locationSuffix = cleanGymCity is not null ? $" ({cleanGymCity})" : string.Empty;
        var text = BuildTextDocument(
            $"""
            ¡HOLA, {cleanOwnerName.ToUpperInvariant()}! TU GIMNASIO YA ESTÁ LISTO
            ============================================================

            Te damos la bienvenida a {BrandName}. Tu espacio de gestión para {cleanGymName}{locationSuffix} ya fue creado.

            ------------------------------------------------------------
            GIMNASIO: {cleanGymName}{locationSuffix}
            CÓDIGO DE INGRESO PARA MIEMBROS: {cleanGymCode}
            (Compártelo en recepción: tus afiliados usan estos 4 números en la pestaña "Miembro" para ingresar a su cuenta).
            ------------------------------------------------------------

            1) CONFIRMA TU CORREO ELECTRÓNICO (válido por 3 días):
            {cleanVerifyUrl}

            2) ENLACE PERMANENTE PARA INGRESAR A TU PANEL:
            {cleanDashboardUrl}
            (Como propietario o personal administrativo, ingresas con tu correo y contraseña sin necesidad del código de 4 dígitos).
            """);

        return new RenderedEmail(subject, html, text);
    }

    public static RenderedEmail BuildPasswordReset(
        string recipientName,
        string resetUrl,
        string? gymName = null,
        string? gymCode = null,
        bool isMember = false)
    {
        var cleanRecipient = CleanSingleLine(recipientName, "hola");
        var cleanResetUrl = NormalizeUrl(resetUrl, AppUrl);
        var cleanGymName = CleanOptionalSingleLine(gymName);
        var cleanGymCode = CleanOptionalSingleLine(gymCode);

        var subject = cleanGymName is not null
            ? $"Restablece tu contraseña - {BrandName} · {cleanGymName}"
            : $"Restablece tu contraseña - {BrandName}";

        var preheader =
            $"Recibimos una solicitud para cambiar tu contraseña en {BrandName}. " +
            "Este enlace seguro expira en 1 hora.";

        var encRecipient = Encode(cleanRecipient);
        var encResetUrl = Encode(cleanResetUrl);
        var gymContextHtml = cleanGymName is not null
            ? $" para tu cuenta vinculada a <strong style=\"color: #0f172a;\" class=\"ga-heading\">{Encode(cleanGymName)}</strong>"
            : $" en <strong style=\"color: #0f172a;\" class=\"ga-heading\">{BrandName}</strong>";

        var sb = new StringBuilder()
            .Append($"""
                <p style="margin: 0 0 16px 0; color: #334155; font-family: {FontStack}; font-size: 15px; line-height: 1.65;" class="ga-body">
                  Hola, <strong style="color: #0f172a;" class="ga-heading">{encRecipient}</strong>:
                </p>
                <p style="margin: 0 0 16px 0; color: #334155; font-family: {FontStack}; font-size: 15px; line-height: 1.65;" class="ga-body">
                  Recibimos una solicitud para restablecer tu contraseña{gymContextHtml}. Haz clic en el botón inferior para crear una clave nueva. Por tu seguridad, <strong>este enlace expira en 1 hora</strong> y solo puede utilizarse una vez.
                </p>
                """);

        if (cleanGymName is not null)
        {
            var showMemberCode = isMember && !string.IsNullOrWhiteSpace(cleanGymCode);
            sb.Append(BuildGymIdentityCardHtml(
                cleanGymName,
                gymCity: null,
                roleBadgeText: isMember ? "Cuenta de miembro" : null,
                gymCode: showMemberCode ? cleanGymCode : null,
                codeHelperHtml: showMemberCode
                    ? "Cuando termines de actualizar tu contraseña, usa estos 4 números en la pestaña <strong style=\"color: #0f172a;\">Miembro</strong> para iniciar sesión."
                    : null));
        }
        else if (isMember && cleanGymCode is not null)
        {
            sb.Append(BuildStandaloneCodeCardHtml(
                cleanGymCode,
                "Cuando actualices tu contraseña, recuerda ingresar estos 4 números en la pestaña <strong style=\"color: #0f172a;\">Miembro</strong>."));
        }

        sb.Append(BuildPrimaryButtonHtml("Crear nueva contraseña", encResetUrl))
            .Append($"""
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 0 0 16px 0;">
                  <tr>
                    <td class="ga-subcard" bgcolor="#f8fafc" style="background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 12px; padding: 16px 18px;">
                      <p style="margin: 0; color: #64748b; font-family: {FontStack}; font-size: 13px; line-height: 1.6;" class="ga-muted">
                        <strong style="color: #334155;" class="ga-body">¿No solicitaste este cambio?</strong> Ignora este correo con total tranquilidad. Tu contraseña actual seguirá intacta y nadie podrá modificarla sin acceder a este enlace.
                      </p>
                    </td>
                  </tr>
                </table>
                """)
            .Append(BuildFallbackLinkHtml("¿El botón no abre? Copia y pega este enlace de recuperación en tu navegador:", encResetUrl));

        var html = WrapDocumentHtml(
            subject: subject,
            preheader: preheader,
            eyebrow: "SEGURIDAD DE TU CUENTA",
            headingHtml: "Restablece tu contraseña",
            innerContentHtml: sb.ToString());

        var textBuilder = new StringBuilder()
            .AppendLine("RESTABLECE TU CONTRASEÑA")
            .AppendLine("============================================================")
            .AppendLine()
            .AppendLine($"Hola, {cleanRecipient}:")
            .AppendLine()
            .Append("Recibimos una solicitud para restablecer tu contraseña")
            .Append(cleanGymName is not null ? $" en {cleanGymName}." : $" en {BrandName}.")
            .AppendLine(" Abre este enlace para definir una contraseña nueva (expira en 1 hora y es de un solo uso):")
            .AppendLine()
            .AppendLine(cleanResetUrl);

        if (cleanGymName is not null || (isMember && cleanGymCode is not null))
        {
            textBuilder.AppendLine()
                .AppendLine("------------------------------------------------------------");
            if (cleanGymName is not null)
            {
                textBuilder.AppendLine($"GIMNASIO: {cleanGymName}");
            }

            if (isMember && cleanGymCode is not null)
            {
                textBuilder.AppendLine($"CÓDIGO DE INGRESO PARA MIEMBROS: {cleanGymCode}");
                textBuilder.AppendLine("(Úsalo en la pestaña \"Miembro\" al volver a iniciar sesión).");
            }

            textBuilder.AppendLine("------------------------------------------------------------");
        }

        textBuilder.AppendLine()
            .AppendLine("¿No solicitaste este cambio? Puedes ignorar este correo. Tu contraseña actual no cambiará.");

        return new RenderedEmail(subject, html, BuildTextDocument(textBuilder.ToString()));
    }

    public static RenderedEmail BuildMemberAccessActivated(
        string memberName,
        string gymName,
        string gymCode,
        string loginUrl,
        bool isReset = false)
    {
        var cleanMemberName = CleanSingleLine(memberName, "miembro");
        var cleanGymName = CleanSingleLine(gymName, "Tu gimnasio");
        var cleanGymCode = CleanSingleLine(gymCode, "0000");
        var cleanLoginUrl = NormalizeUrl(loginUrl, AppUrl);

        var subject = isReset
            ? $"Tu acceso a {cleanGymName} fue actualizado - {BrandName}"
            : $"Tu acceso a {cleanGymName} ya está activo - {BrandName}";

        var preheader = isReset
            ? $"Hola, {cleanMemberName}: recepción actualizó tu acceso a {cleanGymName}. Código del gimnasio: {cleanGymCode}."
            : $"¡Hola, {cleanMemberName}! Ya puedes ver tus rutinas, pagos y progreso en {cleanGymName}. Código: {cleanGymCode}.";

        var eyebrow = isReset ? "ACCESO DE MIEMBRO ACTUALIZADO" : "ACCESO DE MIEMBRO ACTIVADO";
        var encMember = Encode(cleanMemberName);
        var encGym = Encode(cleanGymName);
        var encCode = Encode(cleanGymCode);
        var encLoginUrl = Encode(cleanLoginUrl);

        var headingHtml = isReset
            ? $"Hola, {encMember}: actualizamos tu acceso"
            : $"¡Hola, {encMember}! Ya puedes entrar a tu gimnasio";

        var leadParagraphHtml = isReset
            ? $"El equipo de <strong style=\"color: #0f172a;\" class=\"ga-heading\">{encGym}</strong> actualizó el acceso de tu cuenta en <strong style=\"color: #0f172a;\" class=\"ga-heading\">{BrandName}</strong>. Ya puedes iniciar sesión nuevamente para revisar tu membresía, tus rutinas y tu progreso."
            : $"El equipo de <strong style=\"color: #0f172a;\" class=\"ga-heading\">{encGym}</strong> activó tu portal digital en <strong style=\"color: #0f172a;\" class=\"ga-heading\">{BrandName}</strong>. Desde hoy puedes consultar el estado de tu membresía, tus rutinas de entrenamiento, tus pagos y tu evolución desde el celular.";

        var gymCardHtml = BuildGymIdentityCardHtml(
            cleanGymName,
            gymCity: null,
            roleBadgeText: "Portal de miembro",
            gymCode: cleanGymCode,
            codeHelperHtml:
                "Al entrar al portal, asegúrate de estar en la pestaña <strong style=\"color: #0f172a;\">Miembro</strong> " +
                "y escribe estos 4 números para identificar tu gimnasio.");

        var bodyHtml = new StringBuilder()
            .Append($"""
                <p style="margin: 0 0 16px 0; color: #334155; font-family: {FontStack}; font-size: 15px; line-height: 1.65;" class="ga-body">
                  {leadParagraphHtml}
                </p>
                """)
            .Append(gymCardHtml)
            .Append(BuildPrimaryButtonHtml("Ingresar a mi cuenta", encLoginUrl))
            .Append($"""
                <div style="margin: 0 0 10px 0; color: #0f172a; font-family: {FontStack}; font-size: 14px; font-weight: 700; line-height: 1.4;" class="ga-heading">
                  ¿Cómo iniciar sesión?
                </div>
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 0 0 16px 0;">
                  {BuildStepRowHtml("1", "Abre el enlace de ingreso y verifica que estés en la pestaña <strong style=\"color: #0f172a;\" class=\"ga-heading\">Miembro</strong>.")}
                  {BuildStepRowHtml("2", $"Ingresa el código <strong style=\"color: #064e3b;\">{encCode}</strong> y confirma que en pantalla aparezca <strong style=\"color: #0f172a;\" class=\"ga-heading\">{encGym}</strong>.")}
                  {BuildStepRowHtml("3", "Escribe tu correo electrónico y la contraseña que te entregó recepción.")}
                </table>
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 0 0 16px 0;">
                  <tr>
                    <td class="ga-subcard" bgcolor="#f8fafc" style="background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 12px; padding: 15px 18px;">
                      <p style="margin: 0; color: #64748b; font-family: {FontStack}; font-size: 13px; line-height: 1.6;" class="ga-muted">
                        <strong style="color: #334155;" class="ga-body">Nota de seguridad:</strong> Nunca enviamos contraseñas por correo electrónico. Si deseas elegir una clave personal distinta o no la recuerdas, pulsa <em>«¿Olvidaste tu contraseña?»</em> en la pantalla de ingreso.
                      </p>
                    </td>
                  </tr>
                </table>
                """)
            .Append(BuildFallbackLinkHtml("Enlace directo para entrar a tu cuenta:", encLoginUrl))
            .ToString();

        var html = WrapDocumentHtml(
            subject: subject,
            preheader: preheader,
            eyebrow: eyebrow,
            headingHtml: headingHtml,
            innerContentHtml: bodyHtml);

        var introText = isReset
            ? $"El equipo de {cleanGymName} actualizó el acceso de tu cuenta en {BrandName}."
            : $"El equipo de {cleanGymName} activó tu cuenta digital de miembro en {BrandName}.";

        var text = BuildTextDocument(
            $"""
            {(isReset ? "TU ACCESO DE MIEMBRO FUE ACTUALIZADO" : "TU ACCESO DE MIEMBRO YA ESTÁ ACTIVO")}
            ============================================================

            Hola, {cleanMemberName}:

            {introText}

            ------------------------------------------------------------
            GIMNASIO: {cleanGymName}
            CÓDIGO DE INGRESO PARA MIEMBROS: {cleanGymCode}
            ------------------------------------------------------------

            CÓMO INGRESAR:
            1. Abre el portal: {cleanLoginUrl}
            2. En la pestaña "Miembro", escribe el código de 4 dígitos: {cleanGymCode}
            3. Confirma que aparezca "{cleanGymName}" e inicia sesión con tu correo y la contraseña que te indicó recepción.

            Nota de seguridad: Por tu protección nunca enviamos contraseñas por correo. Si prefieres definir tu propia clave ahora mismo, usa "¿Olvidaste tu contraseña?" en la pantalla de inicio de sesión.
            """);

        return new RenderedEmail(subject, html, text);
    }

    public static RenderedEmail BuildStaffWelcome(
        string staffName,
        string roleLabelEs,
        string gymName,
        string loginUrl)
    {
        var cleanStaffName = CleanSingleLine(staffName, "equipo");
        var cleanRoleLabel = CleanSingleLine(roleLabelEs, "Personal");
        var cleanGymName = CleanSingleLine(gymName, "Tu gimnasio");
        var cleanLoginUrl = NormalizeUrl(loginUrl, AppUrl);

        var subject = $"Bienvenido al equipo de {cleanGymName} - {BrandName}";
        var preheader =
            $"Hola, {cleanStaffName}: tu cuenta como {cleanRoleLabel} en {cleanGymName} ya está activa en {BrandName}.";

        var encStaff = Encode(cleanStaffName);
        var encRole = Encode(cleanRoleLabel);
        var encGym = Encode(cleanGymName);
        var encLoginUrl = Encode(cleanLoginUrl);

        var gymCardHtml = BuildGymIdentityCardHtml(
            cleanGymName,
            gymCity: null,
            roleBadgeText: $"Rol asignado: {cleanRoleLabel}",
            gymCode: null,
            codeHelperHtml: null);

        var bodyHtml = new StringBuilder()
            .Append($"""
                <p style="margin: 0 0 16px 0; color: #334155; font-family: {FontStack}; font-size: 15px; line-height: 1.65;" class="ga-body">
                  La administración de <strong style="color: #0f172a;" class="ga-heading">{encGym}</strong> habilitó tu cuenta de trabajo con el perfil de <strong style="color: #059669;">{encRole}</strong> en <strong style="color: #0f172a;" class="ga-heading">{BrandName}</strong>.
                </p>
                """)
            .Append(gymCardHtml)
            .Append(BuildPrimaryButtonHtml("Ingresar al panel del gimnasio", encLoginUrl))
            .Append($"""
                <div style="margin: 0 0 10px 0; color: #0f172a; font-family: {FontStack}; font-size: 14px; font-weight: 700; line-height: 1.4;" class="ga-heading">
                  Instrucciones para tu primer ingreso:
                </div>
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 0 0 16px 0;">
                  {BuildStepRowHtml("1", "Abre el panel de Gym Assist y selecciona <strong style=\"color: #0f172a;\" class=\"ga-heading\">Entrar como admin</strong> (el personal no necesita código de 4 dígitos).")}
                  {BuildStepRowHtml("2", $"Inicia sesión con tu correo electrónico y la contraseña inicial configurada por la administración de <strong style=\"color: #0f172a;\" class=\"ga-heading\">{encGym}</strong>.")}
                  {BuildStepRowHtml("3", "Si deseas cambiar tu clave por una personal en cualquier momento, utiliza la opción <em>«¿Olvidaste tu contraseña?»</em> en la pantalla de acceso.")}
                </table>
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 0 0 16px 0;">
                  <tr>
                    <td class="ga-subcard" bgcolor="#f8fafc" style="background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 12px; padding: 15px 18px;">
                      <p style="margin: 0; color: #64748b; font-family: {FontStack}; font-size: 13px; line-height: 1.6;" class="ga-muted">
                        <strong style="color: #334155;" class="ga-body">Seguridad ante todo:</strong> Por política de protección de cuentas, jamás enviamos contraseñas en texto plano por correo electrónico.
                      </p>
                    </td>
                  </tr>
                </table>
                """)
            .Append(BuildFallbackLinkHtml("Enlace directo al panel de trabajo:", encLoginUrl))
            .ToString();

        var html = WrapDocumentHtml(
            subject: subject,
            preheader: preheader,
            eyebrow: "INVITACIÓN AL EQUIPO",
            headingHtml: $"¡Bienvenido al equipo, {encStaff}!",
            innerContentHtml: bodyHtml);

        var text = BuildTextDocument(
            $"""
            ¡BIENVENIDO AL EQUIPO, {cleanStaffName.ToUpperInvariant()}!
            ============================================================

            La administración de {cleanGymName} creó tu cuenta en {BrandName}.

            ------------------------------------------------------------
            GIMNASIO: {cleanGymName}
            ROL ASIGNADO: {cleanRoleLabel}
            ------------------------------------------------------------

            CÓMO INICIAR SESIÓN:
            1. Ingresa al panel: {cleanLoginUrl}
            2. Selecciona "Entrar como admin" (el personal ingresa directamente sin código de 4 dígitos).
            3. Usa tu correo electrónico y la contraseña inicial que te entregó la administración del gimnasio.

            Nota de seguridad: Nunca enviamos contraseñas por correo electrónico. Si prefieres definir tu propia clave personal, usa "¿Olvidaste tu contraseña?" en la pantalla de inicio de sesión.
            """);

        return new RenderedEmail(subject, html, text);
    }

    private static string WrapDocumentHtml(
        string subject,
        string preheader,
        string eyebrow,
        string headingHtml,
        string innerContentHtml)
    {
        var encSubject = Encode(subject);
        var encPreheader = Encode(preheader);
        var encEyebrow = Encode(eyebrow);
        var currentYear = DateTimeOffset.UtcNow.Year.ToString(CultureInfo.InvariantCulture);

        return $$"""
            <!DOCTYPE html>
            <html lang="es" xmlns="http://www.w3.org/1999/xhtml">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1.0">
              <meta http-equiv="X-UA-Compatible" content="IE=edge">
              <meta name="x-apple-disable-message-reformatting">
              <meta name="format-detection" content="telephone=no,address=no,email=no,date=no,url=no">
              <meta name="color-scheme" content="light dark">
              <meta name="supported-color-schemes" content="light dark">
              <title>{{encSubject}}</title>
              <style>
                :root {
                  color-scheme: light dark;
                  supported-color-schemes: light dark;
                }
                body, table, td, a {
                  -webkit-text-size-adjust: 100%;
                  -ms-text-size-adjust: 100%;
                }
                table, td {
                  mso-table-lspace: 0pt;
                  mso-table-rspace: 0pt;
                }
                body {
                  margin: 0 !important;
                  padding: 0 !important;
                  width: 100% !important;
                  background-color: #f8fafc;
                }
                @media screen and (max-width: 600px) {
                  .ga-shell {
                    padding: 16px 12px !important;
                  }
                  .ga-header-pad {
                    padding: 18px 20px !important;
                  }
                  .ga-card-pad {
                    padding: 28px 20px !important;
                  }
                  .ga-h1 {
                    font-size: 22px !important;
                  }
                  .ga-code-digits {
                    font-size: 26px !important;
                  }
                }
                @media (prefers-color-scheme: dark) {
                  body, .ga-canvas {
                    background-color: #020617 !important;
                  }
                  .ga-card {
                    background-color: #0f172a !important;
                    border-color: #1e293b !important;
                  }
                  .ga-heading {
                    color: #f8fafc !important;
                  }
                  .ga-body {
                    color: #cbd5e1 !important;
                  }
                  .ga-muted {
                    color: #94a3b8 !important;
                  }
                  .ga-gym-box {
                    background-color: #064e3b !important;
                    border-color: #047857 !important;
                  }
                  .ga-gym-initials {
                    background-color: #065f46 !important;
                    color: #a7f3d0 !important;
                  }
                  .ga-gym-name {
                    color: #ecfdf5 !important;
                  }
                  .ga-gym-city {
                    color: #a7f3d0 !important;
                  }
                  .ga-code-box {
                    background-color: #022c22 !important;
                    border-color: #10b981 !important;
                  }
                  .ga-code-label {
                    color: #6ee7b7 !important;
                  }
                  .ga-code-digits {
                    color: #ecfdf5 !important;
                  }
                  .ga-subcard {
                    background-color: #1e293b !important;
                    border-color: #334155 !important;
                  }
                  .ga-divider {
                    border-top-color: #1e293b !important;
                  }
                }
              </style>
            </head>
            <body class="ga-canvas" style="margin: 0; padding: 0; background-color: #f8fafc; font-family: {{FontStack}};">
              <span style="display: none !important; font-size: 1px; color: #f8fafc; line-height: 1px; max-height: 0px; max-width: 0px; opacity: 0; overflow: hidden; mso-hide: all;">{{encPreheader}}&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;&#847;&zwnj;&nbsp;</span>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#f8fafc" class="ga-canvas" style="background-color: #f8fafc; width: 100%;">
                <tr>
                  <td align="center" class="ga-shell" style="padding: 32px 16px;">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width: 600px; width: 100%;">
                      <!-- Header Banner -->
                      <tr>
                        <td>
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#0a1628" style="background-color: #0a1628; border-radius: 16px; overflow: hidden;">
                            <tr>
                              <td bgcolor="#10b981" height="4" style="background-color: #10b981; height: 4px; font-size: 0; line-height: 0;">&nbsp;</td>
                            </tr>
                            <tr>
                              <td class="ga-header-pad" style="padding: 22px 32px;">
                                <table role="presentation" cellpadding="0" cellspacing="0" border="0" width="100%">
                                  <tr>
                                    <td width="38" valign="middle" style="width: 38px;">
                                      <table role="presentation" cellpadding="0" cellspacing="0" border="0" width="38" height="38">
                                        <tr>
                                          <td align="center" valign="middle" width="38" height="38" bgcolor="#059669" style="width: 38px; height: 38px; background-color: #059669; border-radius: 10px; color: #ffffff; font-family: {{FontStack}}; font-size: 14px; font-weight: 800; letter-spacing: 0.04em; text-align: center; line-height: 38px;">GA</td>
                                        </tr>
                                      </table>
                                    </td>
                                    <td valign="middle" style="padding-left: 14px;">
                                      <div style="color: #ffffff; font-family: {{FontStack}}; font-size: 18px; font-weight: 700; line-height: 1.2; margin: 0;">{{BrandName}}</div>
                                      <div style="color: #6ee7b7; font-family: {{FontStack}}; font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.18em; line-height: 1.4; margin-top: 3px;">{{BrandSuite}}</div>
                                    </td>
                                  </tr>
                                </table>
                              </td>
                            </tr>
                          </table>
                        </td>
                      </tr>
                      <tr>
                        <td height="14" style="height: 14px; font-size: 0; line-height: 0;">&nbsp;</td>
                      </tr>
                      <!-- Main Content Card -->
                      <tr>
                        <td bgcolor="#ffffff" class="ga-card ga-card-pad" style="background-color: #ffffff; border: 1px solid #e2e8f0; border-radius: 16px; padding: 36px 32px;">
                          <div style="color: #059669; font-family: {{FontStack}}; font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.18em; line-height: 1.4; margin: 0 0 8px 0;">
                            {{encEyebrow}}
                          </div>
                          <h1 class="ga-heading ga-h1" style="margin: 0 0 18px 0; color: #0f172a; font-family: {{FontStack}}; font-size: 24px; font-weight: 700; line-height: 1.3; letter-spacing: -0.01em;">
                            {{headingHtml}}
                          </h1>
                          {{innerContentHtml}}
                        </td>
                      </tr>
                      <!-- Footer -->
                      <tr>
                        <td align="center" style="padding: 26px 16px 12px 16px; text-align: center;">
                          <p class="ga-body" style="margin: 0 0 6px 0; color: #334155; font-family: {{FontStack}}; font-size: 13px; font-weight: 700; line-height: 1.5;">
                            {{BrandName}}
                          </p>
                          <p class="ga-muted" style="margin: 0 0 14px 0; color: #64748b; font-family: {{FontStack}}; font-size: 13px; line-height: 1.5;">
                            {{BrandTagline}}
                          </p>
                          <p class="ga-muted" style="margin: 0 0 14px 0; color: #94a3b8; font-family: {{FontStack}}; font-size: 12px; line-height: 1.8;">
                            <a href="{{HomeUrl}}" target="_blank" rel="noopener noreferrer" style="color: #059669; text-decoration: none; font-weight: 600;">Inicio</a>
                            &nbsp;&middot;&nbsp;
                            <a href="{{AppUrl}}" target="_blank" rel="noopener noreferrer" style="color: #059669; text-decoration: none; font-weight: 600;">Ingresar al panel</a>
                            &nbsp;&middot;&nbsp;
                            <a href="{{TermsUrl}}" target="_blank" rel="noopener noreferrer" style="color: #64748b; text-decoration: none;">Términos de uso</a>
                            &nbsp;&middot;&nbsp;
                            <a href="{{PrivacyUrl}}" target="_blank" rel="noopener noreferrer" style="color: #64748b; text-decoration: none;">Política de privacidad</a>
                          </p>
                          <p class="ga-muted" style="margin: 0; color: #94a3b8; font-family: {{FontStack}}; font-size: 12px; line-height: 1.5;">
                            &copy; {{currentYear}} {{BrandName}}. Todos los derechos reservados.
                          </p>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }

    private static string BuildGymIdentityCardHtml(
        string gymName,
        string? gymCity,
        string? roleBadgeText,
        string? gymCode,
        string? codeHelperHtml)
    {
        var encInitials = Encode(ComputeGymInitials(gymName));
        var encGymName = Encode(gymName);

        var sb = new StringBuilder()
            .Append($"""
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 20px 0 24px 0;">
                  <tr>
                    <td bgcolor="#ecfdf5" class="ga-gym-box" style="background-color: #ecfdf5; border: 1px solid #a7f3d0; border-radius: 14px; padding: 20px;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                        <tr>
                          <td width="44" valign="middle" style="width: 44px;">
                            <table role="presentation" cellpadding="0" cellspacing="0" border="0" width="44" height="44">
                              <tr>
                                <td align="center" valign="middle" width="44" height="44" bgcolor="#d1fae5" class="ga-gym-initials" style="width: 44px; height: 44px; background-color: #d1fae5; color: #047857; border-radius: 12px; font-family: {FontStack}; font-weight: 800; font-size: 15px; text-align: center; line-height: 44px;">{encInitials}</td>
                              </tr>
                            </table>
                          </td>
                          <td valign="middle" style="padding-left: 14px;">
                            <div class="ga-gym-name" style="color: #064e3b; font-family: {FontStack}; font-size: 17px; font-weight: 700; line-height: 1.3; margin: 0;">{encGymName}</div>
                """);

        if (!string.IsNullOrWhiteSpace(gymCity))
        {
            sb.Append($"""
                            <div class="ga-gym-city" style="color: #047857; font-family: {FontStack}; font-size: 13px; line-height: 1.4; margin-top: 2px;">{Encode(gymCity)}</div>
                """);
        }

        if (!string.IsNullOrWhiteSpace(roleBadgeText))
        {
            sb.Append($"""
                            <div style="margin-top: 6px;">
                              <span style="display: inline-block; background-color: #d1fae5; color: #065f46; border-radius: 999px; padding: 3px 10px; font-family: {FontStack}; font-size: 11px; font-weight: 700; letter-spacing: 0.04em;">{Encode(roleBadgeText)}</span>
                            </div>
                """);
        }

        sb.Append("""
                          </td>
                        </tr>
                      </table>
            """);

        if (!string.IsNullOrWhiteSpace(gymCode))
        {
            sb.Append(BuildInnerCodeShowcaseHtml(gymCode, codeHelperHtml, addTopSpacing: true));
        }

        sb.Append("""
                    </td>
                  </tr>
                </table>
            """);

        return sb.ToString();
    }

    private static string BuildStandaloneCodeCardHtml(string gymCode, string? codeHelperHtml) =>
        $"""
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin: 20px 0 24px 0;">
          <tr>
            <td bgcolor="#ecfdf5" class="ga-gym-box" style="background-color: #ecfdf5; border: 1px solid #a7f3d0; border-radius: 14px; padding: 20px;">
              {BuildInnerCodeShowcaseHtml(gymCode, codeHelperHtml, addTopSpacing: false)}
            </td>
          </tr>
        </table>
        """;

    private static string BuildInnerCodeShowcaseHtml(string gymCode, string? codeHelperHtml, bool addTopSpacing)
    {
        var encCode = Encode(gymCode);
        var topMargin = addTopSpacing ? "margin-top: 16px;" : "margin-top: 0;";
        var helperBlock = !string.IsNullOrWhiteSpace(codeHelperHtml)
            ? $"""<p class="ga-muted" style="margin: 8px 0 0 0; color: #64748b; font-family: {FontStack}; font-size: 13px; line-height: 1.55;">{codeHelperHtml}</p>"""
            : string.Empty;

        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="{topMargin}">
              <tr>
                <td align="center" bgcolor="#ffffff" class="ga-code-box" style="background-color: #ffffff; border: 1px dashed #34d399; border-radius: 12px; padding: 14px 18px; text-align: center;">
                  <div class="ga-code-label" style="color: #059669; font-family: {FontStack}; font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.16em; line-height: 1.4;">
                    CÓDIGO DE INGRESO PARA MIEMBROS
                  </div>
                  <div class="ga-code-digits" style="margin-top: 6px; color: #064e3b; font-family: {MonoFontStack}; font-size: 30px; font-weight: 800; letter-spacing: 0.35em; padding-left: 0.35em; line-height: 1.2;">
                    {encCode}
                  </div>
                  {helperBlock}
                </td>
              </tr>
            </table>
            """;
    }

    private static string BuildPrimaryButtonHtml(string label, string encodedHref) =>
        $"""
        <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin: 24px 0;">
          <tr>
            <td align="center" bgcolor="#10b981" style="background-color: #10b981; border-radius: 12px;">
              <a href="{encodedHref}" target="_blank" rel="noopener noreferrer" style="background-color: #10b981; color: #ffffff; font-family: {FontStack}; font-weight: 700; font-size: 15px; text-decoration: none; padding: 14px 28px; display: inline-block; border-radius: 12px;">{Encode(label)}</a>
            </td>
          </tr>
        </table>
        """;

    private static string BuildStepRowHtml(string stepNumber, string stepBodyHtml) =>
        $"""
        <tr>
          <td width="28" valign="top" style="width: 28px; padding: 0 0 10px 0;">
            <span style="display: inline-block; width: 22px; height: 22px; line-height: 22px; text-align: center; border-radius: 999px; background-color: #ecfdf5; color: #047857; font-family: {FontStack}; font-size: 12px; font-weight: 700;">{Encode(stepNumber)}</span>
          </td>
          <td valign="top" class="ga-body" style="padding: 1px 0 10px 6px; color: #334155; font-family: {FontStack}; font-size: 14px; line-height: 1.55;">
            {stepBodyHtml}
          </td>
        </tr>
        """;

    private static string BuildFallbackLinkHtml(string caption, string encodedUrl) =>
        $"""
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top: 22px;">
          <tr>
            <td class="ga-divider" style="border-top: 1px solid #e2e8f0; padding-top: 18px;">
              <p class="ga-muted" style="margin: 0 0 6px 0; color: #64748b; font-family: {FontStack}; font-size: 13px; line-height: 1.5;">
                {Encode(caption)}
              </p>
              <p style="margin: 0; font-family: {FontStack}; font-size: 13px; line-height: 1.55; word-break: break-all;">
                <a href="{encodedUrl}" target="_blank" rel="noopener noreferrer" style="color: #059669; text-decoration: underline;">{encodedUrl}</a>
              </p>
            </td>
          </tr>
        </table>
        """;

    private static string BuildTextDocument(string body)
    {
        var currentYear = DateTimeOffset.UtcNow.Year.ToString(CultureInfo.InvariantCulture);
        return $"""
            {BrandName} · {BrandSuite}
            {BrandTagline}

            {body.Trim()}

            ------------------------------------------------------------
            Inicio: {HomeUrl}
            Ingresar al panel: {AppUrl}
            Términos de uso: {TermsUrl}
            Política de privacidad: {PrivacyUrl}

            © {currentYear} {BrandName}. Todos los derechos reservados.
            """;
    }

    private static string ComputeGymInitials(string? gymName)
    {
        if (string.IsNullOrWhiteSpace(gymName))
        {
            return "GA";
        }

        var parts = gymName
            .Trim()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
        {
            return "GA";
        }

        if (parts.Length == 1)
        {
            var elements = StringInfo.GetTextElementEnumerator(parts[0]);
            var first = elements.MoveNext() ? elements.GetTextElement() : string.Empty;
            var second = elements.MoveNext() ? elements.GetTextElement() : string.Empty;
            var single = string.Concat(first, second).ToUpperInvariant();
            return string.IsNullOrWhiteSpace(single) ? "GA" : single;
        }

        var firstInitial = StringInfo.GetNextTextElement(parts[0], 0);
        var secondInitial = StringInfo.GetNextTextElement(parts[1], 0);
        return string.Concat(firstInitial, secondInitial).ToUpperInvariant();
    }

    private static string CleanSingleLine(string? value, string fallback)
    {
        var cleaned = CleanOptionalSingleLine(value);
        return string.IsNullOrEmpty(cleaned) ? fallback : cleaned;
    }

    private static string? CleanOptionalSingleLine(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();
    }

    private static string NormalizeUrl(string? url, string fallback)
    {
        var cleaned = CleanOptionalSingleLine(url);
        if (string.IsNullOrEmpty(cleaned))
        {
            return fallback;
        }

        if (cleaned.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            cleaned.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            cleaned.StartsWith('/'))
        {
            return cleaned;
        }

        return fallback;
    }

    private static string Encode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
