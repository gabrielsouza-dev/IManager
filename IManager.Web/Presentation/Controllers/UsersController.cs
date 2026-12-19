using IManager.Web.Application.Interfaces;
using IManager.Web.Domain.Consts;
using IManager.Web.Presentation.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IManager.Web.Presentation.Controllers;

[Authorize(Policy = Policies.StaffOrAdmin)]
public class UsersController : Controller
{
    private readonly IAccountService _accountService;
    private readonly IUserService _UserService;
    private readonly IDepartmentService _departmentService;
    private readonly IPayslipService _payslipService;

    public UsersController(IAccountService accountService, IUserService userService, IDepartmentService departmentService, IPayslipService payslipService)
    {
        _accountService = accountService;
        _UserService = userService;
        _departmentService = departmentService;
        _payslipService = payslipService;
    }

    // GET: Users
    public async Task<IActionResult> Index([FromQuery] string search, [FromQuery] ActiveFilter active = ActiveFilter.Active, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        PagedResult<IndexUserViewModel> model;
        if (User.IsInRole(Role.Staff))
        {
            model = await _UserService.GetPagedAsync(page, pageSize, active, search: search);
        }
        else
        {
            var companyId = Guid.Parse(User.FindFirst("CompanyId")!.Value);
            model = await _UserService.GetPagedAsync(page, pageSize, active, companyId, search);
        }

        return View(model);
    }

    public async Task<IActionResult> _UsersTable([FromQuery] Guid? companyId, [FromQuery] Guid? departmentId,
        [FromQuery] Guid? jobTitleId, [FromQuery] string? search, [FromQuery] ActiveFilter active = ActiveFilter.Active,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        search = search ?? string.Empty;

        // Só os Details mandam o filtro do pai (companyId, departmentId ou jobTitleId); a paginação e o form o devolvem
        // pelo _TableScopeFields e pelo asp-route-*, e é assim que o modo compacto persiste
        var compact = companyId != null || departmentId != null || jobTitleId != null;

        // Só Staff escolhe a empresa; os demais ficam presos à própria
        if (!User.IsInRole(Role.Staff))
            companyId = GetCompanyId();

        var model = await _UserService.GetPagedAsync(page, pageSize, active, companyId, search, departmentId, jobTitleId);

        ViewData["PagedAction"] = nameof(_UsersTable);
        ViewData["CompanyId"] = companyId;
        ViewData["DepartmentId"] = departmentId;
        ViewData["JobTitleId"] = jobTitleId;
        ViewData["Compact"] = compact;

        return PartialView("_UsersTable", model);
    }

    // Fica aqui e não no PayslipsController, que exige Role.User
    public async Task<IActionResult> _PayslipsTable([FromQuery] Guid employeeId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        if (employeeId == Guid.Empty) return BadRequest();

        Guid? companyId = User.IsInRole(Role.Staff) ? null : GetCompanyId();

        var model = await _payslipService.GetPagedByUserAsync(employeeId, page, pageSize, companyId);

        ViewData["PagedAction"] = nameof(_PayslipsTable);
        ViewData["EmployeeId"] = employeeId;

        return PartialView("_PayslipsTable", model);
    }

    // GET: Users/Details/5
    public async Task<IActionResult> Details(Guid? id)
    {
        if (id == null) return NotFound();

        var userProfile = await _UserService.GetDetailsViewModelByIdAsync(id.Value);
        if (userProfile == null) return NotFound();

        return View(userProfile);
    }

    // GET: Users/Edit/5
    public async Task<IActionResult> Edit(Guid? id)
    {
        if (id == null) return NotFound();
        
        var model = await _accountService.GetEditAccountViewModelByIdAsync(id.Value);
        if (model == null) return NotFound();

        await AddDepartmentsHierarchyViewBagAsync(model.CompanyId);

        return View(model);
    }

    // POST: Users/Edit/5
    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, EditAccountViewModel model)
    {
        if (id != model.Id) return NotFound();

        if (!ModelState.IsValid)
        {
            await AddDepartmentsHierarchyViewBagAsync(model.CompanyId);
            return View(model);
        }

        var result = await _accountService.EditAccountAsync(id, model);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error);

            TempData[ToastMessages.Error] = $"Erro - {string.Join(", ", result.Errors)}.";
            await AddDepartmentsHierarchyViewBagAsync(model.CompanyId);
            return View(model);
        }

        TempData[ToastMessages.Success] = "Dados atualizados com sucesso!";

        return RedirectToAction("Details", new { id });
    }

    // GET: Users/Delete/5
    public async Task<IActionResult> Delete(Guid? id)
    {
        if (id == null) return NotFound();

        var userProfile = await _accountService.GetDetailsViewModelByIdAsync(id.Value);
        if (userProfile == null) return NotFound();

        return View(userProfile);
    }

    // POST: Users/Delete/5
    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(Guid id)
    {
        if (id == Guid.Empty) return NotFound();

        var result = await _accountService.SoftDeleteAsync(id);
        if (!result.Succeeded)
        {
            TempData[ToastMessages.Error] = $"Erro - {string.Join(", ", result.Errors)}";
            return RedirectToAction(nameof(Index));
        }

        TempData[ToastMessages.Success] = "Usuário atualizado com sucesso!";
        return RedirectToAction(nameof(Index));
    }

    private async Task AddDepartmentsHierarchyViewBagAsync(Guid CompanyId)
    {
        ViewBag.Departments = await _departmentService.GetDepartmentsHierarchyViewModelAsync(CompanyId);
    }

    private Guid GetCompanyId() => Guid.Parse(User.FindFirst("CompanyId")!.Value);
}