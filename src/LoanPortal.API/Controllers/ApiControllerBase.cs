using Microsoft.AspNetCore.Mvc;

namespace LoanPortal.API.Controllers;

/// <summary>Common base: JSON API, automatic model validation, versioned routes under /api/v1.</summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase;
