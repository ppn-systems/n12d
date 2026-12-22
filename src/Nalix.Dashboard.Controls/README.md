# Nalix.Dashboard.Controls

The dashboard's design system, without dependencies: Razor components, scoped CSS and two small scripts
(`js/plot.js`, chart pointing; `js/dialog.js`, closing a dialog). Icons and fonts come from AtmosOS.

## Assets a host must link (in this order)

```html
<link rel="stylesheet" href="_content/Nalix.Dashboard.Controls/fonts.css" />
<link rel="stylesheet" href="_content/Nalix.Dashboard.Controls/tokens.css" />
<link rel="stylesheet" href="_content/Nalix.Dashboard.Controls/ui.css" />
```

- `tokens.css` — colours (ink on neutral grey, status and `--chart-1..7`), radii and layers, light and dark, switched by
  `data-theme` on `<html>` or the OS preference.
- `fonts.css` — IBM Plex Sans and Be Vietnam Pro (bundled woff2, OFL).
- `ui.css` — base styles, `.ad-page__head/__title/__hint`, layout utilities.
- `icons/` — AtmosOS monochrome SVG icons, painted with `currentColor` through a CSS mask.

## Texts

The components use `IStringLocalizer<Resources.Language>` and `FieldNames` (names of report fields). Register them in the host:

```csharp
builder.Services.AddSingleton<UiLanguage>();
builder.Services.AddSingleton<FieldNames>();
builder.Services.AddSingleton(typeof(IStringLocalizer<>), typeof(ResxStringLocalizer<>));
```

## Components

| Component | Purpose |
| :--- | :--- |
| `UiCard` | Surface with optional title/subtitle/actions header and footer. |
| `UiStatGroup`, `UiStat` | Figures side by side: label, big value, sub-line, clickable. |
| `UiLanes` | One lane per measurement over a shared time axis, read together at the pointer (`UiLane`). |
| `UiLineChart` | One large multi-series chart with the same pointing (`UiChartSeries`) and limits (`UiChartLimit`). |
| `UiTable`, `UiReportView` | Generic rendering of a JSON report (`ReportNode`) with sortable tables. Long tables can be searched and draw only the rows in view. |
| `UiButton`, `UiBadge`, `UiSegmented` | Actions, status pills, segmented choice. |
| `UiDialog` | Modal dialog over the native `<dialog>`; a bottom sheet on phones. `Dismissible="false"` while something runs. |
| `UiField`, `UiTextInput`, `UiNumberInput`, `UiQuantityInput`, `UiSelect`, `UiSwitch` | Form controls. |
| `UiEmpty`, `UiSkeleton` | Empty and loading states. |
| `UiIcon` | AtmosOS nav icon set (`Icons/NavIcons.cs`), shared SVG assets (`shared/x`) and n12d aliases. |
| `UiFormat` | Number, byte, duration, percent and time formatting. |
| `UiUnit` | The way back: units per metric, and reading typed values such as `1.5 GiB`. |
