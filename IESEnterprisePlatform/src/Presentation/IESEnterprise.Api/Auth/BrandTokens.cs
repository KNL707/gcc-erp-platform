namespace IESEnterprise.Api.Auth;

/// <summary>
/// ClarionSuite brand token single source of truth — Session L1.
///
/// Locked values (do not change without design sign-off):
///   PrimaryBase, Accent, NeutralText — per the approved brand guide.
///
/// Everything else below (AccentHover, CardSurface, BorderColor, Danger*,
/// TextSecondary, TextOnDark) is DERIVED — not independently specified in
/// the brand guide. If the brand guide is ever updated with explicit values
/// for these, replace the derived value here and both consuming screens
/// pick it up automatically.
///
/// Consumed by:
///   - LoginCss (Program.cs, file-scoped class) — email + password login screens
///   - Workspace.cshtml / WorkspaceModel — workspace-picker screen
///
/// "Background Neutral / clean workspace" hex from the brand guide is NOT
/// included here — it was illegible in the uploaded brand guide image and
/// must not be guessed into production CSS. Get the exact value confirmed,
/// then add it as a new constant here.
/// </summary>
public static class BrandTokens
{
    // ── Locked (brand guide) ────────────────────────────────────────────────

    public const string AccentGradientEnd = "#C026D3";  // magenta, gradient end

    /// Primary Base — banner background, page background.
    public const string PrimaryBase = "#0B192C";

    /// Secondary Accent — primary CTA buttons, links, focus states.
    public const string Accent = "#4F46E5";

    /// System Neutral — reserved for body text/borders per the brand guide.
    /// Not currently used directly on the dark login/workspace screens (which
    /// use TextOnDark/TextSecondary instead for contrast reasons) — kept here
    /// for any future light-background surface that needs it.
    public const string NeutralText = "#1E293B";

    // ── Derived — not in the brand guide, flag for design review if wanted ──

    /// Hover/active variant of Accent. The brand guide only specifies the
    /// base accent; every interactive element needs a distinguishable hover
    /// state, so this is a lightened derivative, not an independently
    /// specified brand color.
    public const string AccentHover = "#5B52F0";

    /// Card surface — one shade lighter than PrimaryBase so the centered
    /// card reads as a distinct layer against the banner/page background,
    /// matching the approved mockup's visual hierarchy.
    public const string CardSurface = "#13233B";

    /// Border color for inputs and card edges — a muted midpoint between
    /// PrimaryBase and NeutralText.
    public const string BorderColor = "#2A3B52";

    /// Muted/secondary text — subtitles, helper text, placeholders.
    public const string TextSecondary = "#94A3B8";

    /// Primary text color for use on the dark banner/card backgrounds.
    public const string TextOnDark = "#E2E8F0";

    /// Error/danger state colors. NOT part of the ClarionSuite brand guide —
    /// no on-brand error color was specified, so this is a conventional red.
    /// Flag for design review if a branded error treatment is wanted later.
    public const string Danger = "#FCA5A5";
    public const string DangerBg = "#3B1F1F";
    public const string DangerBorder = "#7F1D1D";

    // ── Typography ───────────────────────────────────────────────────────────

    public const string FontFamily =
        "'Roboto', -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif";

    // ── Banner asset ─────────────────────────────────────────────────────────

    /// Default banner logo path — Session L1's "simple version" of the
    /// swappable-banner requirement. Served via app.UseStaticFiles() from
    /// wwwroot/branding/logo-banner.svg. Ops can replace that file directly
    /// with zero code change to rebrand — every tenant sees the same banner.
    ///
    /// Per-tenant banner resolution (reading a path from Tenant/
    /// BrandingSettings config, falling back to this default) is a
    /// documented FUTURE extension point — deliberately NOT built in this
    /// session. See BuildBannerHtml() (LoginHtml.cs) for the runtime fallback
    /// chain if this file is ever missing/broken.
    public const string DefaultBannerPath = "/branding/ClarionSphere CRM Login banner.png";
}