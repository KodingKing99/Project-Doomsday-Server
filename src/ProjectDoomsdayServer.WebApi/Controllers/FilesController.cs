using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectDoomsdayServer.Application.Files;
using ProjectDoomsdayServer.Application.Files.Requests;
using ProjectDoomsdayServer.Application.Files.Results;
using ProjectDoomsdayServer.Application.Interfaces;
using ProjectDoomsdayServer.Domain.Models.Input;
using ProjectDoomsdayServer.Domain.Models.TextExtraction;
using ProjectDoomsdayServer.WebApi.Extensions;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.WebApi.Controllers;

[ApiController]
[Route("files")]
[Authorize]
public sealed class FilesController(
    IFileService fileService,
    [FromKeyedServices(ExportFormats.Csv)] IFileExportService csvExportService,
    [FromKeyedServices(ExportFormats.Excel)] IFileExportService excelExportService
) : ControllerBase
{
    private readonly IFileService _fileService = fileService;
    private readonly IFileExportService _csvExportService = csvExportService;
    private readonly IFileExportService _excelExportService = excelExportService;

    [HttpPost]
    [ProducesResponseType<CreateFileResult>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CreateFileResult>> Create(
        [FromBody] CreateFileInput record,
        CancellationToken cancellationToken
    )
    {
        var userId = User.GetUserId();
        var result = await _fileService.CreateAsync(
            new CreateFileRequest { Input = record, AuthenticatedUserId = userId },
            cancellationToken
        );
        return CreatedAtAction(nameof(GetById), new { id = result.File.Id }, result);
    }

    [HttpPut("{id}")]
    [ProducesResponseType<File>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<File>> Update(
        string id,
        [FromBody] File record,
        CancellationToken cancellationToken
    )
    {
        var userId = User.GetUserId();

        if (string.IsNullOrEmpty(record.FileName))
        {
            return BadRequest("FileName is required.");
        }

        var result = await _fileService.UpdateAsync(
            new UpdateFileRequest
            {
                Id = id,
                AuthenticatedUserId = userId,
                FileName = record.FileName,
                ContentType = record.ContentType,
                SizeBytes = record.SizeBytes,
                HashSha256 = record.HashSha256,
                Metadata = record.Metadata ?? [with(StringComparer.Ordinal)],
            },
            cancellationToken
        );
        return Ok(result);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<File>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<File>>> List(
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default
    )
    {
        var userId = User.GetUserId();
        take = Math.Clamp(take, 1, 200);
        return Ok(
            await _fileService.ListAsync(
                new ListFileRequest
                {
                    AuthenticatedUserId = userId,
                    Take = take,
                    Skip = skip,
                },
                cancellationToken
            )
        );
    }

    [HttpGet("{id}")]
    [ProducesResponseType<File>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<File>> GetById(string id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var file = await _fileService.GetAsync(
            new GetFileRequest { Id = id, AuthenticatedUserId = userId },
            cancellationToken
        );
        return Ok(file);
    }

    [HttpGet("{id}/content")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Download(string id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var fileMetadata = await _fileService.GetAsync(
            new GetFileRequest { Id = id, AuthenticatedUserId = userId },
            cancellationToken
        );

        var stream = await _fileService.DownloadAsync(
            new DownloadFileRequest { Id = id, AuthenticatedUserId = userId },
            cancellationToken
        );
        return File(stream, fileMetadata.ContentType, fileMetadata.FileName ?? fileMetadata.Id);
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        await _fileService.DeleteAsync(
            new DeleteFileRequest { Id = id, AuthenticatedUserId = userId },
            cancellationToken
        );
        return NoContent();
    }

    [HttpPost("{id}/extractExpenseInfo")]
    [ProducesResponseType<ExtractionInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ExtractionInfo>> Extract(
        string id,
        [FromQuery] bool force = false,
        CancellationToken cancellationToken = default
    )
    {
        var userId = User.GetUserId();
        var result = await _fileService.ExtractExpenseInformationAsync(
            new ExtractExpenseImageInfoRequest
            {
                AuthenticatedUserId = userId,
                Id = id,
                Force = force,
            },
            cancellationToken
        );
        return Ok(result);
    }

    [HttpGet("{id}/export/csv")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "text/csv")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExportToCsv(
        string id,
        CancellationToken cancellationToken = default
    )
    {
        var userId = User.GetUserId();
        var result = await _csvExportService.ExportFile(
            new ExportFileRequest { AuthenticatedUserId = userId, FileId = id },
            cancellationToken
        );
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpGet("{id}/export/excel")]
    [ProducesResponseType<FileContentResult>(
        StatusCodes.Status200OK,
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExportToExcel(
        string id,
        CancellationToken cancellationToken = default
    )
    {
        var userId = User.GetUserId();
        var result = await _excelExportService.ExportFile(
            new ExportFileRequest { AuthenticatedUserId = userId, FileId = id },
            cancellationToken
        );
        return File(result.Content, result.ContentType, result.FileName);
    }
}
