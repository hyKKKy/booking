using booking.Common;
using booking.Data;
using booking.Domain;
using booking.DTOs.Search;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Search
{
    public class SearchService : ISearchService
    {
        // Until lists are paginated, the cheapest results are returned and the rest is cut off.
        public const int MaxResults = 100;

        private readonly AppDbContext _context;
        private readonly TimeProvider _timeProvider;

        public SearchService(AppDbContext context, TimeProvider timeProvider)
        {
            _context = context;
            _timeProvider = timeProvider;
        }

        public async Task<Result<IReadOnlyList<RoomTypeSearchResultDto>>> SearchRoomTypesAsync(
            SearchRoomTypesQuery query,
            CancellationToken cancellationToken)
        {
            var stay = StayRules.Validate(query.CheckIn, query.CheckOut, HotelTimeZone.EarliestToday(_timeProvider));
            if (!stay.IsSuccess)
            {
                return Result<IReadOnlyList<RoomTypeSearchResultDto>>.Failure(stay.Error!.Type, stay.Error.Message);
            }

            // Query-string values are not trimmed by the JSON converter, so this is done here.
            var city = query.City.Trim();
            if (city.Length < HotelLimits.CityMin)
            {
                return Result<IReadOnlyList<RoomTypeSearchResultDto>>.Failure(
                    ErrorType.Validation, $"City must be at least {HotelLimits.CityMin} characters.");
            }

            // Invariant on this side, so the match does not depend on the server's culture.
            var cityLower = city.ToLowerInvariant();

            // Five queries for any number of results: candidates, free rooms, prices, cover photos and ratings.
            var candidates = await _context.RoomTypes
                .Where(rt => rt.Hotel.Status == HotelStatus.Active
                    && rt.Hotel.City.ToLower() == cityLower && rt.Capacity >= query.Guests && rt.Rooms.Any())
                .Select(rt => new Candidate(
                    rt.Id,
                    rt.Name,
                    rt.Capacity,
                    rt.Description,
                    rt.BasePrice,
                    rt.Rooms.Count,
                    rt.HotelId,
                    rt.Hotel.Name,
                    rt.Hotel.City,
                    rt.Hotel.Address,
                    rt.Hotel.TimeZoneId))
                .ToListAsync(cancellationToken);

            // The check above only rejects dates that are past everywhere; here, those past at this hotel.
            candidates = [.. candidates.Where(c => query.CheckIn >= HotelTimeZone.Today(_timeProvider, c.TimeZoneId))];

            var ids = candidates.Select(c => c.Id).ToList();

            var freeByType = (await _context.InventoryDays
                    .Where(d => ids.Contains(d.RoomTypeId) && d.Date >= query.CheckIn && d.Date < query.CheckOut)
                    .Select(d => new { d.RoomTypeId, d.Date, Free = d.Total - d.Booked - d.Held })
                    .ToListAsync(cancellationToken))
                .GroupBy(d => d.RoomTypeId)
                .ToDictionary(g => g.Key, g => g.ToDictionary(d => d.Date, d => d.Free));

            var overridesByType = (await _context.PriceOverrides
                    .Where(po => ids.Contains(po.RoomTypeId) && po.Date >= query.CheckIn && po.Date < query.CheckOut)
                    .Select(po => new { po.RoomTypeId, po.Date, po.Price })
                    .ToListAsync(cancellationToken))
                .GroupBy(po => po.RoomTypeId)
                .ToDictionary(g => g.Key, g => g.ToDictionary(po => po.Date, po => po.Price));

            var hotelIds = candidates.Select(c => c.HotelId).Distinct().ToList();
            var covers = (await _context.HotelPhotos
                    .Where(p => hotelIds.Contains(p.HotelId) && p.Status == PhotoStatus.Approved)
                    .OrderBy(p => p.Position)
                    .ThenBy(p => p.Id)
                    .Select(p => new { p.HotelId, p.Id })
                    .ToListAsync(cancellationToken))
                .GroupBy(p => p.HotelId)
                .ToDictionary(g => g.Key, g => g.First().Id);

            var ratings = await _context.Reviews
                .Where(r => hotelIds.Contains(r.HotelId) && !r.Hidden)
                .GroupBy(r => r.HotelId)
                .Select(g => new { HotelId = g.Key, Count = g.Count(), Mean = g.Average(r => (double)r.Rating) })
                .ToDictionaryAsync(r => r.HotelId, cancellationToken);

            var results = new List<RoomTypeSearchResultDto>();
            foreach (var candidate in candidates)
            {
                var free = freeByType.GetValueOrDefault(candidate.Id) ?? new Dictionary<DateOnly, int>();
                int available = AvailabilityCalculator.AvailableRooms(candidate.RoomCount, free, query.CheckIn, query.CheckOut);
                if (available == 0)
                {
                    continue;
                }

                IReadOnlyDictionary<DateOnly, decimal> overrides =
                    overridesByType.GetValueOrDefault(candidate.Id) ?? new Dictionary<DateOnly, decimal>();
                var nights = PriceCalculator.Nightly(candidate.BasePrice, overrides, query.CheckIn, query.CheckOut);

                var rating = ratings.GetValueOrDefault(candidate.HotelId);
                results.Add(new RoomTypeSearchResultDto
                {
                    RoomTypeId = candidate.Id,
                    RoomTypeName = candidate.Name,
                    Capacity = candidate.Capacity,
                    Description = candidate.Description,
                    HotelId = candidate.HotelId,
                    HotelName = candidate.HotelName,
                    City = candidate.City,
                    Address = candidate.Address,
                    CoverPhotoId = covers.TryGetValue(candidate.HotelId, out var coverId) ? coverId : null,
                    ReviewCount = rating?.Count ?? 0,
                    AverageRating = RatingRules.Average(rating?.Mean),
                    AvailableRooms = available,
                    TotalPrice = nights.Sum(n => n.Price),
                    Nights = nights.Select(n => new NightPriceDto { Date = n.Date, Price = n.Price }).ToList()
                });
            }

            IReadOnlyList<RoomTypeSearchResultDto> ordered = results
                .OrderBy(r => r.TotalPrice)
                .ThenBy(r => r.HotelName)
                .ThenBy(r => r.RoomTypeName)
                .ThenBy(r => r.RoomTypeId)
                .Take(MaxResults)
                .ToList();
            return Result<IReadOnlyList<RoomTypeSearchResultDto>>.Success(ordered);
        }

        private sealed record Candidate(
            Guid Id,
            string Name,
            int Capacity,
            string? Description,
            decimal BasePrice,
            int RoomCount,
            Guid HotelId,
            string HotelName,
            string City,
            string Address,
            string TimeZoneId);
    }
}
