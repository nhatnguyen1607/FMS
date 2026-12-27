# Files

## Purpose

Keeps uploaded files. The table holds the record, the folder in `Files:Folder` the content.

## Data

- Owns: `files`. Any module may point foreign keys at it.
- Reads: `users`.

## Permissions

The module has no endpoints. The module that owns the record a file belongs to checks the permission before it saves or opens the file.

## Interfaces

- Offers: `IFileStore`, which saves a file inside the transaction of the caller and opens it again, and `PdfUpload`, which reads one PDF from a request, has it scanned and sends one back. Sending records who took the file and from which record. History never displays or searches uploaded names. It shows PDF and size when the download has a file id.
- Uses: none.

## Business rules

- Only PDF. The scanner ceiling of 2 GB plus 1 MB for form fields and framing applies to the whole request. Reject oversized declared lengths before reading and enforce the same limit while streaming (413). The start and the end of the content are checked, not only the name. An endpoint that takes a file carries `PdfUpload.AnySize`; every other request keeps the usual limit of the server.
- `ClamAvScanner` sends every upload to the ClamAV service in `VirusScan:Host` before the change starts. Only the answer that the file is clean lets it in: an infected file gives 400, one that the scanner cannot search to the end 413, a scanner that does not answer 503. Only `PdfUpload` can make an `UploadedFile`, so no module can store a file without a scan. `VirusScan:Skip` counts in Development only.
- The stored name is random. The name that the person sent is only shown, never used as a path.
- The folder is outside the web root. Without a folder an upload is refused.
- A file row never changes. A new upload is a new row.
- `NewFile` deletes the content unless `Keep` is called after the commit.

## Checks

- `dotnet test --solution backend/Fms.slnx` with `FMS_TEST_DB` set
