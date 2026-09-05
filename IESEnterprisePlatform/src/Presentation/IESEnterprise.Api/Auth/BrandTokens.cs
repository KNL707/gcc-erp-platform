namespace IESEnterprise.Api.Auth;

/// <summary>
/// ClarionSphere brand token single source of truth.
///
/// SESSION NOTE (rebrand): the previous "ClarionSuite" brand guide (Session L1)
/// locked PrimaryBase/Accent/NeutralText and said not to change them without
/// design sign-off. The approved ClarionSphere mock (split-screen login,
/// gradient CTA, orange tagline accent) supersedes that guide entirely — this
/// is that sign-off. Accent in particular changes from the old solid teal
/// (#008080) to an indigo derived from the new gradient CTA, because a single
/// flat accent color no longer matches the approved design. If a genuinely new
/// brand guide surfaces later, treat these as the new locked baseline going
/// forward, same as before.
///
/// Consumed by:
///   - LoginCss / LoginBanner / LeftPanel (Program.cs, file-scoped classes) —
///     the unified login/change-password/read-only-notice screen shell
///   - Workspace.cshtml / WorkspaceModel — workspace-picker screen (not yet
///     restyled to this palette — out of scope for the login rebuild; pick up
///     when that screen is next touched)
/// </summary>
public static class BrandTokens
{
    // ── Core palette (ClarionSphere) ────────────────────────────────────────

    /// Page/panel base — near-black navy-purple background.
    public const string PrimaryBase = "#0B0A1A";

    /// Primary interactive accent — links, focus rings, checkbox check color.
    /// Derived from GradientStart; single-color contexts (a solid CTA doesn't
    /// exist in this design, only the gradient one) use this instead.
    public const string Accent = "#6D5BF3";

    /// Hover/active variant of Accent.
    public const string AccentHover = "#8471FF";

    /// Orange accent — tagline text, left-panel headline rule, small highlight
    /// accents. Matches the approved mock's "CLARITY ACROSS THE SPHERE" tagline
    /// and the vertical accent bar next to the headline.
    public const string AccentOrange = "#F97316";

    /// Gradient CTA — start (indigo) and end (magenta/fuchsia) stops for the
    /// primary "Sign in" / "Continue" button, per the mock.
    public const string GradientStart = "#4F46E5";
    public const string GradientEnd = "#C026D3";

    /// System Neutral — reserved for any future light-background surface.
    /// Not used on the dark login/workspace screens.
    public const string NeutralText = "#1E293B";

    // ── Derived surfaces ─────────────────────────────────────────────────────

    /// Card surface — the right-panel sign-in card, one shade lighter than
    /// PrimaryBase so it reads as a distinct layer.
    public const string CardSurface = "#12111F";

    /// Border color for inputs and card edges.
    public const string BorderColor = "#262640";

    /// Muted/secondary text — subtitles, helper text, placeholders.
    public const string TextSecondary = "#94A3B8";

    /// Primary text color on dark banner/card backgrounds.
    public const string TextOnDark = "#F1F1F7";

    /// Translucent overlay laid over the left panel's decorative background so
    /// text stays legible regardless of what's behind it.
    public const string PanelOverlay = "rgba(11,10,26,0.55)";

    /// Error/danger state colors. Not part of the brand guide — conventional
    /// red, flag for design review if a branded error treatment is wanted.
    public const string Danger = "#FCA5A5";
    public const string DangerBg = "#3B1F1F";
    public const string DangerBorder = "#7F1D1D";

    // ── Typography ───────────────────────────────────────────────────────────

    public const string FontFamily =
        "'Roboto', -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif";

    // ── Banner asset ─────────────────────────────────────────────────────────

    /// Banner logo path — served via app.UseStaticFiles() from
    /// wwwroot/branding/ClarionSphere CRM Login banner.png. Ops can replace
    /// that file directly with zero code change to rebrand further.
    ///
    /// ACTION NEEDED: place the approved logo lockup PNG at this exact path
    /// (wwwroot/branding/ClarionSphere CRM Login banner.png) before deploying —
    /// this constant already points at the ClarionSphere filename, but the
    /// physical file itself was not part of this code change.
    ///
    /// Per-tenant banner resolution remains a documented FUTURE extension
    /// point — not built here. See LoginBanner (Program.cs) for the runtime
    /// fallback chain if this file is missing/broken.
    public const string DefaultBannerPath = "/branding/ClarionSphere CRM Login banner.png";
}