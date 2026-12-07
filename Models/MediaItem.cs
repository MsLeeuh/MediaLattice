// ============================================================================
// File: Models/MediaItem.cs
// Project: MediaLattice (Personal Media Library Management Web Application)
// Description: Defines the core MediaItem data model, ReadingSession history
//              model (supporting Books, Audiobooks, and Video Games), favorite
//              flagging, computed display/sorting helpers, and category-specific
//              attributes persisted to App_Data/medialattice.json.
// ============================================================================

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace MediaLattice.Models
{
    /// <summary>
    /// Represents a single active or completed reading, listening, or gaming
    /// session so pausing an item does not inflate total active days spent.
    /// </summary>
    public class ReadingSession
    {
        // Date the user began or resumed reading, listening, or playing this item.
        public DateTime StartedOn { get; set; }

        // Date the user either paused or finished this session (null while active).
        public DateTime? EndedOn { get; set; }

        // True if this session concluded with finishing the item;
        // false if the user paused or moved on to another title.
        public bool WasCompleted { get; set; }

        // Calculates inclusive active days for this individual session.
        [JsonIgnore]
        public int ActiveDays
        {
            get
            {
                var end = EndedOn?.Date ?? DateTime.Today;
                var days = (end - StartedOn.Date).Days + 1;
                return days < 1 ? 1 : days;
            }
        }
    }

    /// <summary>
    /// Core domain model representing any physical or digital item in the
    /// user's MediaLattice catalog across all six supported categories.
    /// </summary>
    public class MediaItem
    {
        // --------------------------------------------------------------------
        // 1. Core Shared Metadata & Organization Properties
        // --------------------------------------------------------------------

        // Unique identifier (GUID string) used for routing, edits, and deletes.
        public string Id { get; set; } = Guid.NewGuid().ToString();

        // Full display title of the media item.
        [Required(ErrorMessage = "Title is required.")]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;

        // Primary media category: Books, Movies & TV, Audio, Video Games,
        // Board Games, or Puzzles.
        [Required(ErrorMessage = "Category is required.")]
        [Display(Name = "Category")]
        public string Category { get; set; } = string.Empty;

        // Specific physical or digital format (e.g., Hardcover, Paperback, E-Book,
        // Blu-ray, DVD, VHS, Vinyl, CD, Cassette, 8-Track, Digital, Physical, etc.).
        [Required(ErrorMessage = "Format is required.")]
        [Display(Name = "Format")]
        public string SubFormat { get; set; } = string.Empty;

        // Genre or theme (e.g., Sci-Fi, Mystery, Rock, Strategy, Landscape).
        [Display(Name = "Genre")]
        public string? Genre { get; set; }

        // Release year of the book, film, album, or game.
        [Display(Name = "Release Year")]
        public int? ReleaseYear { get; set; }

        // Date the item was acquired or added to the personal library.
        [DataType(DataType.Date)]
        [Display(Name = "Purchase / Acquired Date")]
        public DateTime? PurchaseDate { get; set; }

        // Cover art URL (populated via metadata API or manual entry/local file).
        [Display(Name = "Cover Art URL")]
        public string? ThumbnailUrl { get; set; }

        // Plot summary, album notes, or game overview.
        [Display(Name = "Synopsis / Notes")]
        public string? Synopsis { get; set; }

        // Optional edition details (e.g., "4-Film Collection", "2-Disc Special Edition").
        [Display(Name = "Edition / Box Set Notes")]
        public string? EditionNotes { get; set; }

        // Optional physical shelf or room location (e.g., "Living Room Bookcase").
        [Display(Name = "Shelf Location")]
        public string? ShelfLocation { get; set; }

        // Optional physical condition (Mint, Good, Fair, Well Loved).
        [Display(Name = "Condition")]
        public string? Condition { get; set; }

        // Marks an item as a personal favorite for quick filtering and Home Hub display.
        [Display(Name = "Favorite")]
        public bool IsFavorite { get; set; }

        // --------------------------------------------------------------------
        // 2. Custody, Loan & Active Progress State Properties
        // --------------------------------------------------------------------

        // Current status: "Available", "Loaned Out", "Lost or Misplaced",
        // "Currently Reading", "Currently Listening", or "Now Playing".
        public string Status { get; set; } = "Available";

        // Name of the person who currently borrowed a physical item.
        [Display(Name = "Loaned To")]
        public string? LoanedTo { get; set; }

        // Date the physical item was loaned out.
        [DataType(DataType.Date)]
        [Display(Name = "Date Loaned")]
        public DateTime? LoanDate { get; set; }

        // Date a physical item was marked Lost or Misplaced.
        [DataType(DataType.Date)]
        [Display(Name = "Date Lost / Misplaced")]
        public DateTime? LostDate { get; set; }

        // True once a Book, Audiobook, or Video Game has been marked as finished.
        public bool IsCompleted { get; set; }

        // Chronological history of reading/listening/gaming sessions (supports pause/resume).
        public List<ReadingSession> ReadingHistory { get; set; } = new List<ReadingSession>();

        // --------------------------------------------------------------------
        // 3. Category-Specific Properties
        // --------------------------------------------------------------------

        // --- Books & Audiobooks ---
        [Display(Name = "Author")]
        public string? Author { get; set; }

        [Display(Name = "Narrator")]
        public string? Narrator { get; set; }

        [Display(Name = "ISBN")]
        public string? Isbn { get; set; }

        [Display(Name = "Page Count")]
        public int? PageCount { get; set; }

        [Display(Name = "Series Name")]
        public string? SeriesName { get; set; }

        [Display(Name = "Book # in Series")]
        public string? SeriesNumber { get; set; }

        [Display(Name = "Total Books in Series")]
        public int? SeriesTotal { get; set; }

        // --- Movies & TV ---
        [Display(Name = "Director / Creator")]
        public string? Director { get; set; }

        [Display(Name = "Cast Members")]
        public string? CastMembers { get; set; }

        [Display(Name = "Content Rating")]
        public string? ContentRating { get; set; }

        [Display(Name = "Runtime (Minutes)")]
        public int? RuntimeMinutes { get; set; }

        // --- Audio (Music) ---
        [Display(Name = "Artist / Band")]
        public string? Artist { get; set; }

        [Display(Name = "Record Label")]
        public string? RecordLabel { get; set; }

        [Display(Name = "Track Count")]
        public int? TrackCount { get; set; }

        // --- Video Games ---
        [Display(Name = "Platform / Console")]
        public string? Platform { get; set; }

        [Display(Name = "Developer / Publisher")]
        public string? Developer { get; set; }

        [Display(Name = "ESRB Rating")]
        public string? EsrbRating { get; set; }

        // --- Board Games ---
        [Display(Name = "Designer / Publisher")]
        public string? BoardGamePublisher { get; set; }

        [Display(Name = "Player Count")]
        public string? PlayerCount { get; set; }

        [Display(Name = "Play Time (Minutes)")]
        public string? PlayTimeMinutes { get; set; }

        // --- Puzzles ---
        [Display(Name = "Puzzle Brand")]
        public string? PuzzleBrand { get; set; }

        [Display(Name = "Piece Count")]
        public int? PieceCount { get; set; }

        [Display(Name = "Dimensions")]
        public string? Dimensions { get; set; }

        // --------------------------------------------------------------------
        // 4. Computed Display, Sorting & Status Helpers (Not Persisted to JSON)
        // --------------------------------------------------------------------

        /// <summary>
        /// Returns the title stripped of leading English articles ("A ", "An ", "The ")
        /// so A-Z letter bar filtering and alphabetical sorting order titles naturally.
        /// </summary>
        [JsonIgnore]
        public string SortTitle
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Title)) return string.Empty;

                var trimmed = Title.Trim();
                string[] articles = { "The ", "An ", "A " };

                foreach (var article in articles)
                {
                    if (trimmed.StartsWith(article, StringComparison.OrdinalIgnoreCase) &&
                        trimmed.Length > article.Length)
                    {
                        return trimmed.Substring(article.Length).TrimStart();
                    }
                }

                return trimmed;
            }
        }

        /// <summary>
        /// Returns the uppercase first character of SortTitle (or "#" if non-alphabetic)
        /// for matching against the A-Z filter bar.
        /// </summary>
        [JsonIgnore]
        public string SortLetter
        {
            get
            {
                if (string.IsNullOrWhiteSpace(SortTitle)) return "#";
                char first = char.ToUpperInvariant(SortTitle[0]);
                return (first >= 'A' && first <= 'Z') ? first.ToString() : "#";
            }
        }

        /// <summary>
        /// Identifies whether this item is a digital-only format (which cannot be loaned out).
        /// </summary>
        [JsonIgnore]
        public bool IsDigital =>
            string.Equals(SubFormat, "E-Book", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(SubFormat, "Audiobook", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(SubFormat, "Digital", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Identifies whether this item supports Currently Reading, Currently Listening,
        /// or Now Playing session tracking (Books, Audiobooks, and Video Games).
        /// </summary>
        [JsonIgnore]
        public bool SupportsProgressTracking =>
            string.Equals(Category, "Books", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(SubFormat, "Audiobook", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Category, "Video Games", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the active status label appropriate for this item's category/format.
        /// </summary>
        [JsonIgnore]
        public string ActiveProgressStatusLabel =>
            string.Equals(Category, "Video Games", StringComparison.OrdinalIgnoreCase)
                ? "Now Playing"
                : (string.Equals(SubFormat, "Audiobook", StringComparison.OrdinalIgnoreCase)
                    ? "Currently Listening"
                    : "Currently Reading");

        /// <summary>
        /// Returns the currently open reading/listening/gaming session, if one is active.
        /// </summary>
        [JsonIgnore]
        public ReadingSession? ActiveSession =>
            ReadingHistory.LastOrDefault(s => s.EndedOn == null);

        /// <summary>
        /// Sums active days across all recorded reading/listening/gaming sessions,
        /// excluding gaps when the user paused the title.
        /// </summary>
        [JsonIgnore]
        public int TotalActiveDays =>
            ReadingHistory.Sum(s => s.ActiveDays);

        /// <summary>
        /// Calculates the number of days a physical item has been loaned out.
        /// </summary>
        [JsonIgnore]
        public int DaysLoanedOut =>
            (Status == "Loaned Out" && LoanDate.HasValue)
                ? Math.Max(0, (DateTime.Today - LoanDate.Value.Date).Days)
                : 0;

        /// <summary>
        /// Calculates the number of days a physical item has been marked Lost or Misplaced.
        /// </summary>
        [JsonIgnore]
        public int DaysLost =>
            (Status == "Lost or Misplaced" && LostDate.HasValue)
                ? Math.Max(0, (DateTime.Today - LostDate.Value.Date).Days)
                : 0;

        /// <summary>
        /// Returns the local fallback cover image path matched to the item's category
        /// whenever an external thumbnail URL is blank or fails to load.
        /// </summary>
        [JsonIgnore]
        public string EffectiveThumbnailUrl
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(ThumbnailUrl))
                {
                    return ThumbnailUrl.Trim();
                }

                return (Category?.Trim().ToLowerInvariant()) switch
                {
                    "books" => "/images/default-book.png",
                    "movies & tv" => "/images/default-movie.png",
                    "audio" => "/images/default-audio.png",
                    "video games" => "/images/default-videogame.png",
                    "board games" => "/images/default-boardgame.png",
                    "puzzles" => "/images/default-puzzle.png",
                    _ => "/images/default-book.png"
                };
            }
        }
    }
}