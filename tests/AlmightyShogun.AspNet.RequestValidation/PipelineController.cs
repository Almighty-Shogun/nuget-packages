using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

[ApiController]
[Route("mvc")]
public sealed class PipelineController(IMessageResolver messageResolver) : ControllerBase
{
    [HttpPost("signup")]
    public IActionResult Signup(PipelineSignupRequest request) => Ok("ok");

    [HttpPost("fluent")]
    public IActionResult Fluent(PipelineFluentRequest request) => Ok("ok");

    [HttpPost("non-nullable")]
    public IActionResult NonNullable(PipelineNonNullableRequest request) => Ok("ok");

    [HttpPost("optional")]
    public IActionResult Optional([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PipelineSignupRequest? request)
        => Ok(request is null ? "empty" : "ok");

    [HttpPost("form")]
    public IActionResult Form([FromForm] PipelineFluentRequest request) => Ok("ok");

    [HttpPost("form-optional")]
    public IActionResult FormOptional([FromForm] PipelineFluentRequest? request) => Ok("ok");

    [HttpPost("form-defaulted")]
    public IActionResult FormDefaulted([FromForm] int count = 3) => Ok(count);

    [HttpPost("file")]
    public IActionResult File(IFormFile file) => Ok("ok");

    [HttpPost("file-optional")]
    public IActionResult FileOptional(IFormFile? file) => Ok("ok");

    [HttpGet("query")]
    public IActionResult Query([FromQuery] int count) => Ok(count);

    [HttpGet("query-request")]
    public IActionResult QueryRequest([FromQuery] PipelineFluentRequest request) => Ok("ok");

    [HttpPost("unique")]
    public HttpErrorResult Unique(PipelineFluentRequest request)
        => ValidationErrorResult.Create(messageResolver, "email", "validation.unique", "taken");

    [HttpPost("own-413")]
    public IActionResult OwnPayloadTooLarge() => StatusCode(413);
}
