# SharesOrga

Client-side stock-portfolio analyzer written in **C#**. Parses PDF order
statements from a brokerage into a local data model and surfaces per-security,
per-transaction, and win/loss analysis in a multi-pane WPF UI.

## Tech stack

- **C# / .NET Framework 4.8** — classic ADO-style desktop app, built with the
  pre-modern MSBuild `.csproj` layout (compiled with C# 6).
- **WPF** — declarative XAML UI (`MainWin.xaml`, `UiTemplates/*.xaml`) with code
 -behind view models per pane and a custom `TreeViewItem` for grouped,
  collapsible rows.
- **XML serialization** (`XmlSerializer`, hand-written structures) for the local
  portfolio data model — no ORM, pure POCO mapping.
- **Multi-project solution** — a shared `SharesOrgaCommon` library plus
  `CalcOrderFee` and `GetCurrentRates` helper projects, showing separation of
  concerns and reusable cross-cutting logic.
- **Light testing** — `FluentAssertions` for behavior-spec style unit tests.
- **PDF ingestion** — shell-out to `pdftotext` for text extraction, parsed and
  structured in-memory.

## Screenshot

![SharesOrga main window](screenshot.png)
