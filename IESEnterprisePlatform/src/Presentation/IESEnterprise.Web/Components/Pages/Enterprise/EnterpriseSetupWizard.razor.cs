using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Services;
using Microsoft.AspNetCore.Components;

namespace IESEnterprise.Web.Components.Pages.Enterprise;

public sealed partial class EnterpriseSetupWizard : ComponentBase
{
    // ── Services — [Inject] ONLY here; NO @inject in razor file ──────────────
    [Inject] private ApiClient Api { get; set; } = null!;
    [Inject] private NavigationManager Nav { get; set; } = null!;

    // ── TenantId from claims set in Program.cs POST /account/login ────────────
    [CascadingParameter] private HttpContext? HttpContext { get; set; }

    //private Guid TenantId =>
    //    Guid.TryParse(
    //        HttpContext?.User?.FindFirst("tenant_id")?.Value,
    //        out var tid) ? tid : Guid.Empty;
    [CascadingParameter(Name = "CurrentUserContext")]
    private ICurrentUserContext? CurrentUser { get; set; }
    
    private Guid TenantId => CurrentUser?.TenantId.Value ?? Guid.Empty;

    // ── Wizard state ──────────────────────────────────────────────────────────
    private int _stepIndex = 0;
    private bool _isBusy = false;
    private string? _errorMessage = null;
    private string? _successMessage = null;

    // ── Accumulated IDs ───────────────────────────────────────────────────────
    private Guid _enterpriseId = Guid.Empty;
    private Guid _divisionId = Guid.Empty;
    private Guid _legalEntityId = Guid.Empty;
    private Guid _legalReportingUnitId = Guid.Empty;
    private Guid _businessUnitId = Guid.Empty;

    // ── Names for confirmation card in Step 5 ─────────────────────────────────
    private string _divisionName = string.Empty;
    private string _lruName = string.Empty;

    // ── Form models ───────────────────────────────────────────────────────────
    private CreateEnterpriseModel _enterprise = new();
    private CreateDivisionModel _division = new();
    private CreateLegalEntityModel _legalEntity = new();
    private CreateLruModel _lru = new();
    private CreateBusinessUnitModel _businessUnit = new();
    private CreateDepartmentModel _department = new();

    // ── Department table ──────────────────────────────────────────────────────
    private readonly List<DepartmentRow> _departments = [];

    // ── Dropdown data ─────────────────────────────────────────────────────────
    private readonly List<string> _jurisdictions = ["UAE", "KSA", "BHR"];
    private readonly List<string> _scopeTypes =
        ["CorporateCenter", "SharedService", "BrandOperational"];

    // =========================================================================
    // STEP 1 — CreateEnterprise
    // CreateEnterpriseRequest(Guid TenantId, string Name, string? Description)
    // =========================================================================

    private async Task HandleCreateEnterprise()
    {
        if (string.IsNullOrWhiteSpace(_enterprise.Name))
        { _errorMessage = "Enterprise name is required."; return; }

        await ExecuteAsync(async () =>
        {
            _enterpriseId = await Api.CreateEnterpriseAsync(
                new CreateEnterpriseRequest(
                    TenantId,
                    _enterprise.Name.Trim(),
                    _enterprise.Description?.Trim()));

            _successMessage = $"Enterprise '{_enterprise.Name}' created.";
            _stepIndex = 1;
        });
    }

    // =========================================================================
    // STEP 2 — CreateDivision (Status = Draft)
    // CreateDivisionRequest(Guid TenantId, Guid EnterpriseId, string Name,
    //                       string? Description, Guid? ParentDivisionId)
    // =========================================================================

    private async Task HandleCreateDivision()
    {
        if (string.IsNullOrWhiteSpace(_division.Name))
        { _errorMessage = "Division name is required."; return; }

        await ExecuteAsync(async () =>
        {
            _divisionId = await Api.CreateDivisionAsync(
                new CreateDivisionRequest(
                    TenantId,
                    _enterpriseId,
                    _division.Name.Trim(),
                    _division.Description?.Trim(),
                    null));

            _divisionName = _division.Name.Trim();
            _successMessage = $"Division '{_division.Name}' created (Draft — activates on first Business Unit).";
            _stepIndex = 2;
        });
    }

    // =========================================================================
    // STEP 3 — CreateLegalEntity
    // CreateLegalEntityRequest(Guid TenantId, Guid EnterpriseId, string Name)
    // =========================================================================

    private async Task HandleCreateLegalEntity()
    {
        if (string.IsNullOrWhiteSpace(_legalEntity.Name))
        { _errorMessage = "Legal Entity name is required."; return; }

        await ExecuteAsync(async () =>
        {
            _legalEntityId = await Api.CreateLegalEntityAsync(
                new CreateLegalEntityRequest(
                    TenantId,
                    _enterpriseId,
                    _legalEntity.Name.Trim()));

            _successMessage = $"Legal Entity '{_legalEntity.Name}' created.";
            _stepIndex = 3;
        });
    }

    // =========================================================================
    // STEP 4 — CreateLegalReportingUnit
    // CreateLegalReportingUnitRequest(Guid TenantId, Guid LegalEntityId, string Name,
    //   string Jurisdiction, string TaxRegistrationNumber, string TaxJurisdiction,
    //   string AddressLine1, string? AddressLine2, string City, string Country, string? PostalCode)
    // =========================================================================

    private async Task HandleCreateLru()
    {
        if (!ValidateLru(out var err)) { _errorMessage = err; return; }

        await ExecuteAsync(async () =>
        {
            _legalReportingUnitId = await Api.CreateLegalReportingUnitAsync(
                new CreateLegalReportingUnitRequest(
                    TenantId,
                    _legalEntityId,
                    _lru.Name.Trim(),
                    _lru.Jurisdiction,
                    _lru.TaxRegistrationNumber.Trim(),
                    _lru.TaxJurisdiction.Trim(),
                    _lru.AddressLine1.Trim(),
                    _lru.AddressLine2?.Trim(),
                    _lru.City.Trim(),
                    _lru.Country.Trim(),
                    _lru.PostalCode?.Trim()));

            _lruName = _lru.Name.Trim();
            _successMessage = $"Legal Reporting Unit '{_lru.Name}' created.";
            _stepIndex = 4;
        });
    }

    // =========================================================================
    // STEP 5 — CreateBusinessUnit then auto-ActivateDivision
    // CreateBusinessUnitRequest(Guid TenantId, Guid DivisionId,
    //   Guid LegalReportingUnitId, string Name, string? Description)
    // ActivateDivisionAsync(Guid id, ActivateDivisionRequest(Guid TenantId))
    // =========================================================================

    private async Task HandleCreateBusinessUnit()
    {
        if (string.IsNullOrWhiteSpace(_businessUnit.Name))
        { _errorMessage = "Business Unit name is required."; return; }

        await ExecuteAsync(async () =>
        {
            // 5a — Create Business Unit (joins organisational + legal trees)
            _businessUnitId = await Api.CreateBusinessUnitAsync(
                new CreateBusinessUnitRequest(
                    TenantId,
                    _divisionId,
                    _legalReportingUnitId,
                    _businessUnit.Name.Trim(),
                    _businessUnit.Description?.Trim()));

            // 5b — Auto-activate Division: Draft → Active
            await Api.ActivateDivisionAsync(new ActivateDivisionRequest(TenantId, _divisionId));

            _successMessage =
                $"Business Unit '{_businessUnit.Name}' created. " +
                $"Division '{_divisionName}' is now Active ✓";
            _stepIndex = 5;
        });
    }

    // =========================================================================
    // STEP 6 — CreateDepartment (optional, repeatable, skippable)
    // CreateDepartmentRequest(Guid TenantId, Guid EnterpriseId, string Code,
    //   string Name, string ScopeType, string CostCenterCode)
    // AssignDepartmentAsync(Guid departmentId, AssignDepartmentRequest(TenantId, BusinessUnitId))
    // =========================================================================

    private async Task HandleAddDepartment()
    {
        if (!ValidateDepartment(out var err)) { _errorMessage = err; return; }

        await ExecuteAsync(async () =>
        {
            var deptId = await Api.CreateDepartmentAsync(
                new CreateDepartmentRequest(
                    TenantId,
                    _enterpriseId,
                    _department.Code.Trim().ToUpperInvariant(),
                    _department.Name.Trim(),
                    _department.ScopeType,
                    _department.CostCenterCode.Trim().ToUpperInvariant()));

            // BrandOperational invariant: exactly one BU assignment — auto-assign here
            if (_department.ScopeType == "BrandOperational")
            {
                await Api.AssignDepartmentAsync(new AssignDepartmentToBusinessUnitRequest(TenantId, deptId, _businessUnitId));
            }

            _departments.Add(new DepartmentRow(
                _department.Code.ToUpperInvariant(),
                _department.Name,
                _department.ScopeType,
                _department.CostCenterCode.ToUpperInvariant()));

            _successMessage = $"Department '{_department.Name}' added.";
            _department = new CreateDepartmentModel();
        });
    }

    private void HandleComplete() => _stepIndex = 6;

    // =========================================================================
    // HELPERS
    // =========================================================================

    private async Task ExecuteAsync(Func<Task> action)
    {
        _isBusy = true;
        _errorMessage = null;
        StateHasChanged();
        try
        {
            await action();
        }
        catch (HttpRequestException ex)
        {
            _errorMessage = $"Request failed: {ex.Message}";
        }
        catch (Exception ex)
        {
            _errorMessage = $"Unexpected error: {ex.Message}";
        }
        finally
        {
            _isBusy = false;
            StateHasChanged();
        }
    }

    private bool ValidateLru(out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(_lru.Name))
        { error = "Unit name is required."; return false; }
        if (string.IsNullOrWhiteSpace(_lru.Jurisdiction))
        { error = "Jurisdiction is required."; return false; }
        if (string.IsNullOrWhiteSpace(_lru.TaxRegistrationNumber)
            || _lru.TaxRegistrationNumber.Trim().Length != 15
            || !_lru.TaxRegistrationNumber.Trim().All(char.IsDigit))
        { error = "TRN must be exactly 15 digits."; return false; }
        if (_lru.Jurisdiction == "KSA"
            && (_lru.TaxRegistrationNumber.Trim()[0] != '3'
             || _lru.TaxRegistrationNumber.Trim()[^1] != '3'))
        { error = "KSA TRN must start and end with '3'."; return false; }
        if (string.IsNullOrWhiteSpace(_lru.TaxJurisdiction))
        { error = "Tax Jurisdiction is required."; return false; }
        if (string.IsNullOrWhiteSpace(_lru.AddressLine1))
        { error = "Address Line 1 is required."; return false; }
        if (string.IsNullOrWhiteSpace(_lru.City))
        { error = "City is required."; return false; }
        if (string.IsNullOrWhiteSpace(_lru.Country))
        { error = "Country is required."; return false; }
        return true;
    }

    private bool ValidateDepartment(out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(_department.Code))
        { error = "Code is required."; return false; }
        if (string.IsNullOrWhiteSpace(_department.Name))
        { error = "Name is required."; return false; }
        if (string.IsNullOrWhiteSpace(_department.ScopeType))
        { error = "Scope type is required."; return false; }
        if (string.IsNullOrWhiteSpace(_department.CostCenterCode))
        { error = "Cost Center Code is required."; return false; }
        return true;
    }

    // =========================================================================
    // FORM MODELS — internal to component, never leave presentation layer
    // =========================================================================

    private sealed class CreateEnterpriseModel
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    private sealed class CreateDivisionModel
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    private sealed class CreateLegalEntityModel
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed class CreateLruModel
    {
        public string Name { get; set; } = string.Empty;
        public string Jurisdiction { get; set; } = "UAE";
        public string TaxRegistrationNumber { get; set; } = string.Empty;
        public string TaxJurisdiction { get; set; } = string.Empty;
        public string AddressLine1 { get; set; } = string.Empty;
        public string? AddressLine2 { get; set; }
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string? PostalCode { get; set; }
    }

    private sealed class CreateBusinessUnitModel
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    private sealed class CreateDepartmentModel
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string ScopeType { get; set; } = "BrandOperational";
        public string CostCenterCode { get; set; } = string.Empty;
    }

    private sealed record DepartmentRow(
        string Code, string Name, string ScopeType, string CostCenterCode);
}