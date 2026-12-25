using booking.Common;
using booking.Data;
using booking.DTOs.Members;
using booking.Entities.Enums;
using booking.Services.Audit;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Properties
{
    public class MemberService : IMemberService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLog _audit;

        public MemberService(AppDbContext context, IAuditLog audit)
        {
            _context = context;
            _audit = audit;
        }

        public async Task<Result<IReadOnlyList<MemberDto>>> GetAsync(
            Guid hotelId, Actor actor, CancellationToken cancellationToken)
        {
            var allowed = await _context.CheckOwnerAsync(hotelId, actor, cancellationToken);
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

        public async Task<Result> RemoveAsync(
            Guid hotelId, Guid userId, Actor actor, CancellationToken cancellationToken)
        {
            await using var transaction = await _context.LockTeamAsync(hotelId, cancellationToken);
            var allowed = await _context.CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return allowed;
            }

            var member = await _context.HotelMembers
                .Include(m => m.User)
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
            _audit.Record(actor.UserId, AuditActions.MemberRemoved, AuditTargets.User, userId, hotelId, member.Role.ToString());
            await _context.SaveChangesAsync(cancellationToken);
            // Otherwise someone removed could come back through an invitation they sent or received.
            var email = member.User.Email;
            await _context.HotelInvitations
                .Where(i => i.HotelId == hotelId && (i.InvitedByUserId == userId || i.Email == email))
                .ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }
    }
}
