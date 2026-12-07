# MediaLattice

MediaLattice is an ASP.NET Core MVC (.NET 10.0) web application designed for cataloging personal physical media collections across books, movies, audio, video games, and puzzles. It tracks active items ("Currently Enjoying"), loaned items ("Currently Sharing" with borrower details and dates), and starred favorites, backed by JSON persistence in `App_Data/medialattice.json`.

## Features

Browse and filter physical media across multiple categories with dynamic cover-art display and search/filtering support. Create, view, edit, and delete media entries with full form validation and CRUD persistence. Track what you are actively enjoying, what is currently shared or loaned out, and which items are marked as favorites.

## Tech Stack

Built with C# and ASP.NET Core MVC on .NET 10.0, using Razor views (`.cshtml`), shared layout and navigation (`_Layout.cshtml`), custom styling and static assets in `wwwroot`, and JSON file persistence via `App_Data/medialattice.json`.

## Running Locally

Open the solution in Visual Studio from `D:\MediaLattice` (or run `dotnet run` in the project directory), restore NuGet packages if prompted, and launch using the `https` or `http` profile to view the app in your browser on `localhost`.

## Deployment

Deployed to Azure App Service (`medialattice-lwansley`) over HTTPS. Because catalog updates are stored in `App_Data/medialattice.json`, changes made in one environment (local `localhost` or live Azure) are synced manually when moving data between environments.
