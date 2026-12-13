# ADR 0008: hotel photos

Status: accepted.

## Context
Hotels had no pictures. Photos are files uploaded by partners, so they need storage outside the database,
protection against hostile files and a review before guests see them.

## Decision
- **S3-compatible storage** (`AWSSDK.S3`), so the provider is configuration. Development and tests use SeaweedFS
  in Docker; MinIO's community edition is no longer maintained. A cloud provider is chosen together with hosting.
- **The bucket is private and the API serves the files**, after the same access checks as for other data. A
  public bucket or a presigned link would show an unreviewed photo to anyone who has the address.
- **The web server proxies them** under `/media`: the browser cannot call the API, and the token of a partner or
  admin is in a cookie only that server reads.
- **Every upload is decoded and encoded again** (SkiaSharp, MIT) into a 1600 px and a 480 px WebP. The original is
  not kept, so GPS position and other metadata, and anything hidden in the file, are gone. The orientation flag
  is applied to the pixels first. ImageSharp was not used: it now needs a licence key at build time.
- **Each photo is reviewed on its own.** A new photo is `Pending` while the hotel stays published; sending the
  whole hotel back to review would hide it from guests after every upload. An admin's own upload is approved.
- **Files are written before the row, and deleted after it.** A failure can leave unused files, never a photo
  without its files.

## Consequences
- The API and the web server carry the image traffic. A CDN or a public bucket for approved photos can follow.
- A browser may keep a public photo for 5 minutes after it is taken down or the hotel is suspended.
- Files left by a crash or a failed delete are not collected.
- At most 2 images are processed at once per API instance; further uploads wait.
- Room types have no photos of their own yet.
