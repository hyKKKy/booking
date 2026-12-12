using booking.Common;
using booking.Data;
using booking.DTOs.Members;
using booking.Entities;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Properties
{
    public class MemberService : IMemberService
    {
        private readonly AppDbContext _context;

        public MemberService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Result<IReadOnlyList<MemberDto>>> GetAsync(
            Guid hotelId, Actor actor, CancellationToken cancellationToken)
        {
            var allowed = await CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return Result<IReadOnlyList<MemberDto>>.Failure(allowed.Error!.Type, allowed.Error.Message);
            }

            IReadOnlyList<MemberDto> members = await _context.HotelMembers
                .Where(m => m.HotelId == hotelId)
                .OrderBy(m => m.User.Name)
                .ThenBy(m => m.UserId)
                .Select(m => new MemberDto { UserId = m.UserId, Name = m.User.Name, Email = m.User.Email!, Role = m.Role })
                .ToListAsync(cancellationToken);
            return Result<IReadOnlyList<MemberDto>>.Success(members);
        }

        public async Task<Result<MemberDto>> AddAsync(
            Guid hotelId, AddMemberDto dto, Actor actor, CancellationToken cancellationToken)
        {
            await using var transaction = await LockHotelAsync(hotelId, cancellationToken);
            var allowed = await CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return Result<MemberDto>.Failure(allowed.Error!.Type, allowed.Error.Message);
            }

            // Emails are stored in lower case.
            var email = dto.Email.ToLowerInvariant();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
            if (user == null)
            {
                return Result<MemberDto>.Failure(ErrorType.NotFound, "There is no user with this email.");
            }

            bool isMember = await _context.HotelMembers
                .AnyAsync(m => m.HotelId == hotelId && m.UserId == user.Id, cancellationToken);
            if (isMember)
            {
                return Result<MemberDto>.Failure(ErrorType.Conflict, "This user is already a member of the hotel.");
            }

            _context.HotelMembers.Add(new HotelMember { HotelId = hotelId, UserId = user.Id, Role = dto.Role });
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<MemberDto>.Success(
                new MemberDto { UserId = user.Id, Name = user.Name, Email = user.Email!, Role = dto.Role });
        }

        public async Task<Result> RemoveAsync(
            Guid hotelId, Guid userId, Actor actor, CancellationToken cancellationToken)
        {
            await using var transaction = await LockHotelAsync(hotelId, cancellationToken);
            var allowed = await CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return allowed;
            }

            var member = await _context.HotelMembers
                .FirstOrDefaultAsync(m => m.HotelId == hotelId && m.UserId == userId, cancellationToken);
            if (member == null)
            {
                return Result.Failure(ErrorType.NotFound, "This user is not a member of the hotel.");
            }

            bool isLastOwner = member.Role == MemberRole.Owner && !await _context.HotelMembers.AnyAsync(
                m => m.HotelId == hotelId && m.UserId != userId && m.Role == MemberRole.Owner, cancellationToken);
            if (isLastOwner)
            {
                return Result.Failure(ErrorType.Conflict, "A hotel cannot lose its last owner.");
            }

            _context.HotelMembers.Remove(member);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        // Membership changes of one hotel happen one at a time. Without this, two owners removing
        // each other at the same moment would both see a second owner and leave none.
        private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> LockHotelAsync(
            Guid hotelId, CancellationToken cancellationToken)
        {
            var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await _context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Hotels" WHERE "Id" = {hotelId} FOR NO KEY UPDATE""", cancellationToken);
            return transaction;
        }

        // Strangers are told the hotel does not exist; a manager knows it does and is refused.
        private async Task<Result> CheckOwnerAsync(Guid hotelId, Actor actor, CancellationToken cancellationToken)
        {
            var role = await _context.HotelMembers
                .Where(m => m.HotelId == hotelId && m.UserId == actor.UserId)
                .Select(m => (MemberRole?)m.Role)
                .FirstOrDefaultAsync(cancellationToken);
            bool exists = await _context.Hotels.AnyAsync(h => h.Id == hotelId, cancellationToken);
            if (!exists || (!actor.IsAdmin && role == null))
            {
                return Result.Failure(ErrorType.NotFound, $"Hotel with ID {hotelId} not found.");
            }

            if (!actor.IsAdmin && role != MemberRole.Owner)
            {
                return Result.Failure(ErrorType.Forbidden, "Only an owner of the hotel can manage its members.");
            }

            return Result.Success();
        }
    }
}
