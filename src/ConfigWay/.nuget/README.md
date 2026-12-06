# Kododo.ConfigWay

Runtime configuration editor for ASP.NET Core. View and modify `IOptions<T>` values at runtime through a built-in web UI without restarting the application.

## Install

```bash
dotnet add package Kododo.ConfigWay
dotnet add package Kododo.ConfigWay.UI
dotnet add package Kododo.ConfigWay.PostgreSQL  # optional, for persistence
```

## Setup

```csharp
builder.AddConfigWay(x =>
{
    x.AddOptions<EmailOptions>();
    x.AddOptions<AppOptions>();
    x.AddUiEditor();
    x.UsePostgreSql(builder.Configuration.GetConnectionString("DefaultConnection")!);
});

app.UseConfigWay(); // mounts UI at /config
```

## Registering options

```csharp
// Section name from the type without the "Options" suffix: "Email"
x.AddOptions<EmailOptions>();

// Override explicitly
x.AddOptions<EmailOptions>("Mail");
```

Nested types are supported and rendered as subsections in the UI.

## Supported field types

ConfigWay maps C# property types to dedicated UI controls automatically:

| C# type | UI control |
|---|---|
| `string` | Text input |
| `bool` | Toggle switch |
| `int`, `long`, `double`, `decimal`, … | Numeric input |
| `enum` | Dropdown select |
| `T[]`, `List<T>`, `IList<T>`, … | Collapsible array editor |

Nullable variants (`bool?`, `int?`, etc.) are handled the same way.

Use `[Display(Name = "...")]` on enum members to customise the labels shown in the dropdown. The underlying member name is still used as the stored value.

Collection properties render as an array editor with add and remove buttons. Simple element types (scalars) show one input per item; class element types show a full sub-form per item.

## Validation

```csharp
// Data annotations
builder.Services.AddOptions<EmailOptions>().ValidateDataAnnotations();

// Custom validator
builder.Services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
```

Errors are shown in the UI and the save is blocked until resolved.

## Custom store

```csharp
builder.AddConfigWay(x =>
{
    x.Store = new MyCustomStore(); // implements IStore
    x.AddOptions<AppOptions>();
});
```

## Several replicas

A save reloads the configuration in the instance that handled it. With several replicas sharing one store, let each of them check the store for changes:

```csharp
x.ReloadInterval = TimeSpan.FromSeconds(30);
```

## Store unavailable at startup

By default the app does not start when the store cannot be reached. To start with the other configuration sources and load the overrides once the store answers (retried every `ReloadInterval`, or every 30 seconds):

```csharp
x.AllowStartWithoutStore = true;
```

## Security

Outside the Development environment the editor and its API answer `403` until you decide who may use them:

```csharp
app.UseConfigWay()
   .RequireAuthorization(policy => policy.RequireRole("Admin"));
```

> Use `IOptionsSnapshot<T>` or `IOptionsMonitor<T>` in your code to always get the latest values after a reload.

## Links

- Source: https://github.com/kododo-dev/ConfigWay
