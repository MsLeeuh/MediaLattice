// ============================================================================
// File: Controllers/MediaController.cs
// Project: MediaLattice (Personal Media Library Management Web Application)
// Description: Central MVC controller handling local JSON catalog persistence,
//              Home dashboard summary counts & visual highlights, filtered
//              Library views (A-Z, sub-format, favorites, and keyword search),
//              item creation/editing/deletion, custody/lost/favorite/progress
//              session tracking, and external metadata API lookups.
// ============================================================================

using System.Text.Json;
using MediaLattice.Models;
using MediaLattice.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediaLattice.Controllers
{
    public class MediaController : Controller
    {
        private readonly IWebHostEnvironment _env;
        private readonly MediaMetadataService _metadataService;

        // Thread-safe lock object preventing concurrent file write collisions
        // on App_Data/medialattice.json.
        private static readonly object _fileLock = new object();

        // Shared JSON serializer options for clean, readable local storage.
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public MediaController(
            IWebHostEnvironment env,
            MediaMetadataService metadataService)
        {
            _env = env;
            _metadataService = metadataService;
        }

        // ====================================================================
        // 1. Local JSON Persistence Helpers (App_Data/medialattice.json)
        // ====================================================================

        /// <summary>
        /// Resolves the physical path to App_Data/medialattice.json and ensures
        /// the directory exists.
        /// </summary>
        private string GetCatalogFilePath()
        {
            string appDataDir = Path.Combine(_env.ContentRootPath, "App_Data");
            if (!Directory.Exists(appDataDir))
            {
                Directory.CreateDirectory(appDataDir);
            }

            return Path.Combine(appDataDir, "medialattice.json");
        }

        /// <summary>
        /// Loads the catalog from App_Data/medialattice.json. If the file does
        /// not exist yet, creates an empty catalog file so the user starts
        /// with a clean, user-controlled library.
        /// </summary>
        private List<MediaItem> LoadCatalog()
        {
            lock (_fileLock)
            {
                string filePath = GetCatalogFilePath();

                if (!System.IO.File.Exists(filePath))
                {
                    var emptyCatalog = new List<MediaItem>();
                    SaveCatalogInternal(filePath, emptyCatalog);
                    return emptyCatalog;
                }

                string json = System.IO.File.ReadAllText(filePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new List<MediaItem>();
                }

                return JsonSerializer.Deserialize<List<MediaItem>>(json, _jsonOptions)
                       ?? new List<MediaItem>();
            }
        }

        /// <summary>
        /// Persists the updated catalog list to App_Data/medialattice.json.
        /// </summary>
        private void SaveCatalog(List<MediaItem> items)
        {
            lock (_fileLock)
            {
                string filePath = GetCatalogFilePath();
                SaveCatalogInternal(filePath, items);
            }
        }

        private static void SaveCatalogInternal(string filePath, List<MediaItem> items)
        {
            string json = JsonSerializer.Serialize(items, _jsonOptions);
            System.IO.File.WriteAllText(filePath, json);
        }

        // ====================================================================
        // 2. Primary Views: Home Hub, Filtered Library, Add Form, and About
        // ====================================================================

        /// <summary>
        /// Home Dashboard (/ or /Media/Index): displays active reading/listening/
        /// gaming items, loaned-out physical items, favorites showcase, and
        /// grouped category/format counts.
        /// </summary>
        [HttpGet]
        public IActionResult Index()
        {
            var catalog = LoadCatalog();

            // Category totals for the summary section
            ViewBag.TotalBooks = catalog.Count(m => m.Category == "Books");
            ViewBag.TotalMovies = catalog.Count(m => m.Category == "Movies & TV");
            ViewBag.TotalAudio = catalog.Count(m => m.Category == "Audio");
            ViewBag.TotalVideoGames = catalog.Count(m => m.Category == "Video Games");
            ViewBag.TotalBoardGames = catalog.Count(m => m.Category == "Board Games");
            ViewBag.TotalPuzzles = catalog.Count(m => m.Category == "Puzzles");
            ViewBag.GrandTotal = catalog.Count;

            // Format breakdowns grouped by category for the Home summary columns
            ViewBag.BookFormats = catalog
                .Where(m => m.Category == "Books")
                .GroupBy(m => m.SubFormat)
                .ToDictionary(g => g.Key, g => g.Count());

            ViewBag.MovieFormats = catalog
                .Where(m => m.Category == "Movies & TV")
                .GroupBy(m => m.SubFormat)
                .ToDictionary(g => g.Key, g => g.Count());

            ViewBag.AudioFormats = catalog
                .Where(m => m.Category == "Audio")
                .GroupBy(m => m.SubFormat)
                .ToDictionary(g => g.Key, g => g.Count());

            ViewBag.VideoGamePlatforms = catalog
                .Where(m => m.Category == "Video Games")
                .GroupBy(m => string.IsNullOrWhiteSpace(m.Platform) ? m.SubFormat : m.Platform!)
                .ToDictionary(g => g.Key, g => g.Count());

            ViewBag.BoardGameFormats = catalog
                .Where(m => m.Category == "Board Games")
                .GroupBy(m => m.SubFormat)
                .ToDictionary(g => g.Key, g => g.Count());

            ViewBag.PuzzleFormats = catalog
                .Where(m => m.Category == "Puzzles")
                .GroupBy(m => m.SubFormat)
                .ToDictionary(g => g.Key, g => g.Count());

            // Top dashboard items: Currently Reading, Currently Listening, Now Playing, Loaned Out, or Favorite
            var highlightedItems = catalog
                .Where(m => m.Status == "Currently Reading" ||
                            m.Status == "Currently Listening" ||
                            m.Status == "Now Playing" ||
                            m.Status == "Loaned Out" ||
                            m.IsFavorite)
                .OrderBy(m => m.SortTitle)
                .ToList();

            return View(highlightedItems);
        }

        /// <summary>
        /// Filtered Category Library (/Media/Library): supports filtering by
        /// category, sub-format/platform, favorites-only toggle, A-Z starting
        /// letter (via SortLetter), and multi-field keyword search.
        /// </summary>
        [HttpGet]
        public IActionResult Library(
            string? category,
            string? format,
            string? letter,
            string? search,
            bool favoritesOnly = false)
        {
            var catalog = LoadCatalog();
            IEnumerable<MediaItem> query = catalog;

            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(m => m.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
            }

            if (favoritesOnly)
            {
                query = query.Where(m => m.IsFavorite);
            }

            if (!string.IsNullOrWhiteSpace(format))
            {
                query = query.Where(m =>
                    m.SubFormat.Equals(format, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(m.Platform) &&
                     m.Platform.Equals(format, StringComparison.OrdinalIgnoreCase)));
            }

            // Collect available formats within the current category for quick sub-filter pills
            var availableFormats = query
                .Select(m => m.Category == "Video Games" && !string.IsNullOrWhiteSpace(m.Platform)
                    ? m.Platform!
                    : m.SubFormat)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f)
                .ToList();

            // Collect active A-Z letters present in the filtered category
            var activeLetters = query
                .Select(m => m.SortLetter)
                .Distinct()
                .ToHashSet();

            // Apply A-Z letter bar filter using article-stripped SortLetter
            if (!string.IsNullOrWhiteSpace(letter) && !letter.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(m => m.SortLetter.Equals(letter, StringComparison.OrdinalIgnoreCase));
            }

            // Apply keyword search across Title, Creator/Author/Artist/Director, Genre, Series, and Notes
            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                query = query.Where(m =>
                    (m.Title?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Author?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Director?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Artist?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Developer?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.BoardGamePublisher?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.PuzzleBrand?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Genre?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.SeriesName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.ShelfLocation?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Synopsis?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            var results = query
                .OrderBy(m => m.SortTitle, StringComparer.OrdinalIgnoreCase)
                .ToList();

            ViewBag.SelectedCategory = category ?? "All Media";
            ViewBag.SelectedFormat = format;
            ViewBag.SelectedLetter = string.IsNullOrWhiteSpace(letter) ? "All" : letter.ToUpperInvariant();
            ViewBag.SearchQuery = search;
            ViewBag.FavoritesOnly = favoritesOnly;
            ViewBag.AvailableFormats = availableFormats;
            ViewBag.ActiveLetters = activeLetters;

            return View(results);
        }

        /// <summary>
        /// Displays the multi-tier Add New Media workflow (/Media/Add?category=...).
        /// </summary>
        [HttpGet]
        public IActionResult Add(string? category)
        {
            string normalizedCategory = string.IsNullOrWhiteSpace(category) ? "Books" : category.Trim();

            var model = new MediaItem
            {
                Category = normalizedCategory,
                PurchaseDate = DateTime.Today,
                LoanDate = DateTime.Today,
                LostDate = DateTime.Today,
                Status = "Available"
            };

            return View(model);
        }

        /// <summary>
        /// Validates and persists a newly added media item to App_Data/medialattice.json,
        /// supporting initial Lost/Misplaced status, Loaned Out status, or active
        /// Reading/Listening/Playing sessions.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Add(
            MediaItem item,
            bool startReadingNow = false,
            bool isLoanedOut = false,
            bool isLostOrMisplaced = false)
        {
            if (!ModelState.IsValid)
            {
                return View(item);
            }

            item.Id = Guid.NewGuid().ToString();
            item.Title = item.Title.Trim();

            // Physical items marked Lost or Misplaced retain their catalog entry and track LostDate
            if (isLostOrMisplaced && !item.IsDigital)
            {
                item.Status = "Lost or Misplaced";
                item.LostDate = item.LostDate ?? DateTime.Today;
                item.LoanedTo = null;
                item.LoanDate = null;
            }
            // Physical items marked Loaned Out record borrower name and date loaned
            else if (isLoanedOut && !item.IsDigital && !string.IsNullOrWhiteSpace(item.LoanedTo))
            {
                item.Status = "Loaned Out";
                item.LoanedTo = item.LoanedTo.Trim();
                item.LoanDate = item.LoanDate ?? DateTime.Today;
                item.LostDate = null;
            }
            // Books, Audiobooks, or Video Games started immediately open an active session
            else if (startReadingNow && item.SupportsProgressTracking)
            {
                item.LostDate = null;
                item.LoanedTo = null;
                item.LoanDate = null;
                item.Status = item.ActiveProgressStatusLabel;

                item.ReadingHistory.Add(new ReadingSession
                {
                    StartedOn = DateTime.Today
                });
            }
            else
            {
                item.LostDate = null;
                item.LoanedTo = null;
                item.LoanDate = null;
                item.Status = "Available";
            }

            var catalog = LoadCatalog();
            catalog.Add(item);
            SaveCatalog(catalog);

            TempData["SuccessMessage"] = $"\"{item.Title}\" was added to your {item.Category} library.";
            return RedirectToAction(nameof(Library), new { category = item.Category });
        }

        /// <summary>
        /// About page (/Media/About): documents MediaLattice architecture,
        /// supported formats, API integrations, Lattice suite vision, and
        /// foundational Scripture anchors.
        /// </summary>
        [HttpGet]
        public IActionResult About()
        {
            return View();
        }

        // ====================================================================
        // 3. Favorites, Custody Toggles, Lost/Found Toggles, Inline Edits & Deletion
        // ====================================================================

        /// <summary>
        /// Toggles the IsFavorite flag for an item. Supports AJAX fetch requests
        /// from Library card star icons as well as standard form posts.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ToggleFavorite(string id, string? returnUrl)
        {
            var catalog = LoadCatalog();
            var item = catalog.FirstOrDefault(m => m.Id == id);

            if (item == null)
            {
                return NotFound();
            }

            item.IsFavorite = !item.IsFavorite;
            SaveCatalog(catalog);

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success = true, isFavorite = item.IsFavorite, title = item.Title });
            }

            TempData["SuccessMessage"] = item.IsFavorite
                ? $"Added \"{item.Title}\" to Favorites."
                : $"Removed \"{item.Title}\" from Favorites.";

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Library), new { category = item.Category });
        }

        /// <summary>
        /// Handles status transitions from the More Info modal: starting,
        /// pausing, resuming, or completing a Book/Audiobook/Video Game,
        /// loaning out or returning a physical item, and marking physical items
        /// Lost or Found.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateCustody(
            string id,
            string actionType,
            string? loanedTo,
            DateTime? loanDate,
            DateTime? lostDate,
            DateTime? sessionStartDate,
            string? returnUrl)
        {
            var catalog = LoadCatalog();
            var item = catalog.FirstOrDefault(m => m.Id == id);

            if (item == null)
            {
                return NotFound();
            }

            DateTime effectiveStartDate = (sessionStartDate ?? DateTime.Today).Date;
            if (effectiveStartDate > DateTime.Today)
            {
                effectiveStartDate = DateTime.Today;
            }

            switch (actionType)
            {
                case "StartReading":
                    // Start or resume a reading/listening/gaming session (blocked if loaned out or lost)
                    if (item.SupportsProgressTracking &&
                        item.Status != "Loaned Out" &&
                        item.Status != "Lost or Misplaced")
                    {
                        if (item.ActiveSession == null)
                        {
                            item.ReadingHistory.Add(new ReadingSession
                            {
                                StartedOn = effectiveStartDate
                            });
                        }
                        else if (sessionStartDate.HasValue)
                        {
                            var openSession = item.ActiveSession;
                            if (openSession.EndedOn.HasValue && effectiveStartDate > openSession.EndedOn.Value.Date)
                            {
                                effectiveStartDate = openSession.EndedOn.Value.Date;
                            }
                            openSession.StartedOn = effectiveStartDate;
                        }

                        item.Status = item.ActiveProgressStatusLabel;
                    }
                    break;

                case "PauseReading":
                    // Close the current active session without marking the item finished
                    if (item.ActiveSession != null)
                    {
                        item.ActiveSession.EndedOn = DateTime.Today;
                        item.ActiveSession.WasCompleted = false;
                    }
                    item.Status = "Available";
                    break;

                case "FinishReading":
                    // Close the current active session and mark the title completed
                    if (item.ActiveSession != null)
                    {
                        item.ActiveSession.EndedOn = DateTime.Today;
                        item.ActiveSession.WasCompleted = true;
                    }
                    item.IsCompleted = true;
                    item.Status = "Available";
                    break;

                case "LoanOut":
                    // Loan out physical items only (blocked for digital formats, active sessions, or lost items)
                    if (!item.IsDigital &&
                        item.Status != "Currently Reading" &&
                        item.Status != "Currently Listening" &&
                        item.Status != "Now Playing" &&
                        item.Status != "Lost or Misplaced" &&
                        !string.IsNullOrWhiteSpace(loanedTo))
                    {
                        item.Status = "Loaned Out";
                        item.LoanedTo = loanedTo.Trim();
                        item.LoanDate = loanDate ?? DateTime.Today;
                    }
                    break;

                case "ReturnLoan":
                    // Mark a loaned item as returned to the shelf
                    item.Status = "Available";
                    item.LoanedTo = null;
                    item.LoanDate = null;
                    break;

                case "MarkLost":
                    // Mark a physical item as Lost or Misplaced while keeping it in the catalog
                    if (!item.IsDigital && item.Status != "Loaned Out")
                    {
                        if (item.ActiveSession != null)
                        {
                            item.ActiveSession.EndedOn = DateTime.Today;
                            item.ActiveSession.WasCompleted = false;
                        }
                        item.Status = "Lost or Misplaced";
                        item.LostDate = lostDate ?? DateTime.Today;
                    }
                    break;

                case "FoundItem":
                    // Restore a previously Lost or Misplaced item back to Available
                    item.Status = "Available";
                    item.LostDate = null;
                    break;
            }

            SaveCatalog(catalog);
            TempData["SuccessMessage"] = $"Updated status for \"{item.Title}\".";

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Library), new { category = item.Category });
        }

        /// <summary>
        /// Updates the start date of the currently active session for an item
        /// from the More Info modal.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateSessionStart(string id, DateTime sessionStartDate, string? returnUrl)
        {
            var catalog = LoadCatalog();
            var item = catalog.FirstOrDefault(m => m.Id == id);

            if (item == null)
            {
                return NotFound();
            }

            if (item.ActiveSession != null)
            {
                DateTime chosenStart = sessionStartDate.Date;
                if (chosenStart > DateTime.Today)
                {
                    chosenStart = DateTime.Today;
                }
                if (item.ActiveSession.EndedOn.HasValue && chosenStart > item.ActiveSession.EndedOn.Value.Date)
                {
                    chosenStart = item.ActiveSession.EndedOn.Value.Date;
                }

                item.ActiveSession.StartedOn = chosenStart;
                SaveCatalog(catalog);
                TempData["SuccessMessage"] = $"Updated start date for \"{item.Title}\" to {chosenStart:M/d/yy}.";
            }

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Library), new { category = item.Category });
        }

        /// <summary>
        /// Saves inline edits submitted from the More Info modal's Edit mode.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(MediaItem updated, string? returnUrl)
        {
            var catalog = LoadCatalog();
            var existing = catalog.FirstOrDefault(m => m.Id == updated.Id);

            if (existing == null)
            {
                return NotFound();
            }

            // Update shared core fields
            existing.Title = updated.Title?.Trim() ?? existing.Title;
            existing.SubFormat = updated.SubFormat ?? existing.SubFormat;
            existing.Genre = updated.Genre;
            existing.ReleaseYear = updated.ReleaseYear;
            existing.PurchaseDate = updated.PurchaseDate;
            existing.ThumbnailUrl = updated.ThumbnailUrl;
            existing.Synopsis = updated.Synopsis;
            existing.EditionNotes = updated.EditionNotes;
            existing.ShelfLocation = updated.ShelfLocation;
            existing.Condition = updated.Condition;
            existing.IsFavorite = updated.IsFavorite;

            // Update category-specific fields
            existing.Author = updated.Author;
            existing.Narrator = updated.Narrator;
            existing.Isbn = updated.Isbn;
            existing.PageCount = updated.PageCount;
            existing.SeriesName = updated.SeriesName;
            existing.SeriesNumber = updated.SeriesNumber;
            existing.SeriesTotal = updated.SeriesTotal;

            existing.Director = updated.Director;
            existing.CastMembers = updated.CastMembers;
            existing.ContentRating = updated.ContentRating;
            existing.RuntimeMinutes = updated.RuntimeMinutes;

            existing.Artist = updated.Artist;
            existing.RecordLabel = updated.RecordLabel;
            existing.TrackCount = updated.TrackCount;

            existing.Platform = updated.Platform;
            existing.Developer = updated.Developer;
            existing.EsrbRating = updated.EsrbRating;

            existing.BoardGamePublisher = updated.BoardGamePublisher;
            existing.PlayerCount = updated.PlayerCount;
            existing.PlayTimeMinutes = updated.PlayTimeMinutes;

            existing.PuzzleBrand = updated.PuzzleBrand;
            existing.PieceCount = updated.PieceCount;
            existing.Dimensions = updated.Dimensions;

            SaveCatalog(catalog);
            TempData["SuccessMessage"] = $"Saved changes to \"{existing.Title}\".";

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Library), new { category = existing.Category });
        }

        /// <summary>
        /// Permanently removes a media item after confirmation in the More Info modal.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(string id, string? returnUrl)
        {
            var catalog = LoadCatalog();
            var item = catalog.FirstOrDefault(m => m.Id == id);

            if (item != null)
            {
                string category = item.Category;
                string title = item.Title;
                catalog.Remove(item);
                SaveCatalog(catalog);

                TempData["SuccessMessage"] = $"Deleted \"{title}\" from your library.";

                if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                return RedirectToAction(nameof(Library), new { category });
            }

            return RedirectToAction(nameof(Index));
        }

        // ====================================================================
        // 4. External Metadata Lookup Endpoint (JSON AJAX for Add Form)
        // ====================================================================

        /// <summary>
        /// Queries the category-matched public metadata API (Open Library, OMDb,
        /// MusicBrainz, RAWG, or BoardGameGeek) via MediaMetadataService and
        /// returns up to 5 candidate matches so the user can pick the exact
        /// edition to auto-fill.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> LookupMetadata(string category, string query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return BadRequest(new { error = "Enter a title or ISBN to search." });
            }

            try
            {
                var results = await _metadataService.LookupAsync(category, query);
                return Json(results);
            }
            catch (Exception ex)
            {
                string inner = ex.InnerException != null ? $" ({ex.InnerException.Message})" : "";
                return Json(new
                {
                    error = $"Lookup error: {ex.Message}{inner}. You can still enter fields manually."
                });
            }
        }
    }
}