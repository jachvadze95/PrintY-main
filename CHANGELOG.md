# Changelog

User-visible changes to PrintX and PrintY. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Nothing has been released yet, so everything sits under `Unreleased`, newest day first.

## [Unreleased]

### 2026-12-11

#### Added
- PrintX: Accounts profile, with reading your own profile and renaming its display name (#241).

### 2026-12-10

#### Added
- PrintX: sign in and sign out through the web app's own server (BFF); the browser never holds a token (#174, #186, #200, #204, #221).
- PrintX: Georgian text uses Noto Sans Georgian, and prices can show the lari sign ₾ (#195).
- PrintX: empty Marketplace, Orders and Billing modules, ready for their first features (#213).
- PrintY: Materials, with filament types and getting a filament (#197, #203, #210).
- PrintY: print jobs, with adding a print job with its file and getting a print job (#209, #215, #219).
- PrintX: Catalog models, with creating a model record and reading your own models, one or a page of them (#239).
- PrintX: attach one model file (STL, 3MF or OBJ, up to 100 MB) to your own model; the server checks the extension and the content (#246).

#### Changed
- PrintY: the slicer accepts STL models only until a patched PrusaSlicer is in place; 3MF and OBJ come back with #230 (#231).

#### Removed
- The pre-2026 legacy projects at the repository root (#229).
