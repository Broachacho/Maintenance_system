# DWCC Maintenance Work Order Assignment and Completion System

ASP.NET Core 10 MVC + MySQL (Laragon), following the structure of the class guide.

## Setup

You need the .NET 10 SDK, VS Code and Laragon with MySQL 8, as in the guide.

1. Unzip into `C:\laragon\www\` so you have `C:\laragon\www\DwccWorkOrderSystem`.
2. Start MySQL in Laragon.
3. If your MySQL root account has a password, put it in `appsettings.json` (`Password=...`).
4. Open a terminal in the project folder and run these one at a time:

```
dotnet restore
dotnet tool install --global dotnet-ef --version 10.*
dotnet ef migrations add InitialCreate
dotnet ef database update
dotnet run
```

   (Skip the second line if `dotnet ef` is already installed.) `database update` creates
   `dwcc_maintenance_db` and its tables, so you do not need to create it in HeidiSQL.

5. Open the address shown in the terminal (usually http://localhost:5189).

## First accounts

| Role | Username | Password |
|---|---|---|
| Admin/Supervisor | admin | Admin@123 |
| Maintenance Staff | staff | Staff@123 |
| Requester | requester | Requester@123 |

Change these passwords after logging in (click your name in the menu). For real use, set
`"SeedDemoAccounts": false` in `appsettings.json` **before the first run** so only `admin` is created.

## Try the workflow

1. Log in as `requester` and submit a request.
2. Log in as `staff`, open it, set a target date and accept. Start it, post a note, complete it.
3. Log in as `requester` and rate the work.
4. Log in as `admin` to view the dashboard, reports and audit logs.

Use a private/incognito window if you want two users signed in at once.

## Where each requirement is

| # | Key feature | Main code |
|---|---|---|
| 1 | Login, roles, 5-minute lockout | `Controllers/AccountController.cs`, `Program.cs` |
| 2 | Requests, edit/cancel, duplicate warning | `Controllers/WorkOrdersController.cs`, `Services/WorkOrderService.cs` |
| 3 | Acceptance, target date, workload | `WorkOrderService.AcceptAsync`, `Views/Home/Index.cshtml` |
| 4 | Task handling, progress, hours | `WorkOrderService.StartAsync` / `AddProgressAsync` / `CompleteAsync` |
| 5 | Notifications and unread count | `Controllers/NotificationsController.cs`, `ViewComponents/` |
| 6 | Rating and comment | `WorkOrderService.RateAsync` |
| 7 | Reports, print, CSV, job slip | `Services/ReportService.cs`, `Views/WorkOrders/JobSlip.cshtml` |
| 8 | Users, locations, categories, audit logs | `Controllers/AdminController.cs`, `Services/AuditService.cs` |
| 9 | Status history and overdue flags | `Models/WorkOrder.cs` (`IsOverdue`) |

## Choices made where the requirements did not say

- Accounts are created by the Admin; there is no public sign-up.
- A work order is overdue when it is unfinished and its target date has passed. Pending requests
  have no target date yet, so they are not flagged.
- A possible duplicate is an unfinished request for the same location and room with the same
  category or title. The requester can still submit after confirming.
- Dates use Philippine time (UTC+8).
- The location names are sample values. Rename them under **Locations**.
- Locations and categories are deactivated instead of deleted, so old records stay complete.

## If something fails

- **"Table ... doesn't exist"**: run the two `dotnet ef` commands in step 4.
- **"Unable to connect"**: check that MySQL is started in Laragon and the password matches.
- **Changed a model later**: `dotnet ef migrations add SomeName`, then `dotnet ef database update`.
