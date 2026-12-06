# Kododo.ConfigWay.UI

Embedded web UI for [Kododo.ConfigWay](https://www.nuget.org/packages/Kododo.ConfigWay). View and edit `IOptions<T>` at runtime through a browser.

## Install

```bash
dotnet add package Kododo.ConfigWay
dotnet add package Kododo.ConfigWay.UI
```

## Setup

```csharp
builder.AddConfigWay(x =>
{
    x.AddOptions<EmailOptions>();
    x.AddUiEditor();   // registers UI handlers
});

app.UseConfigWay();      // mounts UI at /config
```

## Custom path

```csharp
app.UseConfigWay("/admin/config");
```

## Authorization

`UseConfigWay()` returns a `RouteGroupBuilder`. Outside the Development environment the editor answers `403` until you decide who may use it:

```csharp
app.UseConfigWay()
   .RequireAuthorization(policy => policy.RequireRole("Admin"));

app.UseConfigWay().AllowAnonymous();   // a public demo
```

## Way.Shell

The editor runs in [Kododo.Way.Shell](https://www.nuget.org/packages/Kododo.Way.Shell): the layout, theme, language and session handling come from the shell. Configure the title, links and user with `services.AddWayShell(o => ...)`, and add `app.UseWayShell("/admin")` for one panel with every Way in the app.

## Features

- All registered sections in one view, or a page per section from the side menu, where the sections form a tree (`Mail:Smtp` is listed under `Mail`, nested objects under their section)
- Nested option objects rendered as collapsible subsections
- Collection properties (`T[]`, `List<T>`, ...) rendered as collapsible array editors with add and remove buttons; items that come from lower config layers (appsettings.json, env vars) are non-deletable
- Edits kept across pages and saved together from a bar that shows the number of unsaved changes, with Save and Discard
- Validation errors shown above the settings
- Search across section names, field names and values with inline highlighting; it also narrows the side menu
- Field type-aware controls: text input for `string`, toggle switch for `bool`, numeric input for numeric types, dropdown for `enum`
- Theme and language (English and Polish) from Way.Shell
- Feature flags view with [Kododo.ConfigWay.FeatureManagement](https://www.nuget.org/packages/Kododo.ConfigWay.FeatureManagement): switches, percentage, time window and targeting forms, a check for a user

## Links

- Source: https://github.com/kododo-dev/ConfigWay
