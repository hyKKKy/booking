using System.Security.Cryptography;
using System.Text;
using booking.Common;
using booking.Data;
using booking.DTOs.Invitations;
using booking.Entities;
using booking.Entities.Enums;
using booking.Services.Audit;
using booking.Services.Email;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Properties
{
    public class InvitationService : IInvitationService
    {
        private readonly AppDbContext _context;
        private readonly TimeProvider _time;

        private readonly IEmailOutbox _outbox;
        private readonly EmailOptions _email;
        private readonly IAuditLog _audit;

        public InvitationService(
            AppDbContext context, TimeProvider time, IEmailOutbox outbox, IOptions<EmailOptions> email, IAuditLog audit)
        {
            _audit = audit;
            _context = context;
            _time = time;
            _outbox = outbox;
            _email = email.Value;
        }

        public async Task<Result<IReadOnlyList<InvitationDto>>> GetAsync(
            Guid hotelId, Actor actor, CancellationToken cancellationToken)
        {
            var allowed = await _context.CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return Result<IReadOnlyList<InvitationDto>>.Failure(allowed.Error!.Type, allowed.Error.Message);
            }

            var now = _time.GetUtcNow();
            IReadOnlyList<InvitationDto> invitations = await _context.HotelInvitations
                .Where(i => i.HotelId == hotelId && i.ExpiresAt > now)
                .OrderBy(i => i.Email)
                .Select(i => new InvitationDto { Id = i.Id, Email = i.Email, Role = i.Role, ExpiresAt = i.ExpiresAt })
                .ToListAsync(cancellationToken);
            return Result<IReadOnlyList<InvitationDto>>.Success(invitations);
        }

        // Answers the same whether or not an account has this email, so it cannot be used to find out.
        public async Task<Result<CreatedInvitationDto>> CreateAsync(
            Guid hotelId, CreateInvitationDto dto, Actor actor, CancellationToken cancellationToken)
        {
            await using var transaction = await _context.LockTeamAsync(hotelId, cancellationToken);
            var allowed = await _context.CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return Result<CreatedInvitationDto>.Failure(allowed.Error!.Type, allowed.Error.Message);
            }

            // Invitations send email to an address the caller chooses, so the caller must own theirs.
            if (!actor.IsAdmin && !await _context.IsEmailConfirmedAsync(actor.UserId, cancellationToken))
            {
                return Result<CreatedInvitationDto>.Failure(
                    ErrorType.Forbidden, EmailNotConfirmed.Message, EmailNotConfirmed.Details);
            }

            var email = dto.Email.ToLowerInvariant();
            // Says nothing new: an owner already sees the emails of the team.
            if (await _context.HotelMembers.AnyAsync(
                m => m.HotelId == hotelId && m.User.Email == email, cancellationToken))
            {
                return Result<CreatedInvitationDto>.Failure(
                    ErrorType.Conflict, "This user is already a member of the hotel.");
            }

            var now = _time.GetUtcNow();
            // A new invitation replaces an earlier one to the same email, so a lost link can be sent again.
            await _context.HotelInvitations
                .Where(i => i.HotelId == hotelId && (i.Email == email || i.ExpiresAt <= now))
                .ExecuteDeleteAsync(cancellationToken);
            int open = await _context.HotelInvitations.CountAsync(i => i.HotelId == hotelId, cancellationToken);
            if (open >= InvitationLimits.PendingPerHotelMax)
            {
                return Result<CreatedInvitationDto>.Failure(
                    ErrorType.Conflict, $"The hotel already has {InvitationLimits.PendingPerHotelMax} open invitations.");
            }

            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var invitation = new HotelInvitation
            {
                HotelId = hotelId,
                Email = email,
                Role = dto.Role,
                TokenHash = Hash(token),
                InvitedByUserId = actor.UserId,
                CreatedAt = now,
                ExpiresAt = now.AddDays(InvitationLimits.LifetimeDays)
            };
            _context.HotelInvitations.Add(invitation);
            // No address in the record: it is personal data, and the invitation itself says where it went.
            _audit.Record(
                actor.UserId, AuditActions.InvitationCreated, AuditTargets.Invitation, invitation.Id, hotelId, dto.Role.ToString());
            await _context.SaveChangesAsync(cancellationToken);

            var approvedName = await _context.Hotels
                .Where(h => h.Id == hotelId && h.Status == HotelStatus.Active)
                .Select(h => h.Name)
                .FirstOrDefaultAsync(cancellationToken);
            var (subject, body) = EmailTemplates.Invitation(
                _email.WebBaseUrl, token, approvedName, InvitationLimits.LifetimeDays);
            bool queued = await _outbox.EnqueueAsync(
                email, EmailKind.HotelInvitation, subject, body, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<CreatedInvitationDto>.Success(new CreatedInvitationDto
            {
                Id = invitation.Id,
                Email = email,
                Role = invitation.Role,
                ExpiresAt = invitation.ExpiresAt,
                Token = token,
                EmailSent = queued
            });
        }

        public async Task<Result> RevokeAsync(
            Guid hotelId, Guid invitationId, Actor actor, CancellationToken cancellationToken)
        {
            await using var transaction = await _context.LockTeamAsync(hotelId, cancellationToken);
            var allowed = await _context.CheckOwnerAsync(hotelId, actor, cancellationToken);
            if (!allowed.IsSuccess)
            {
                return allowed;
            }

            int removed = await _context.HotelInvitations
                .Where(i => i.Id == invitationId && i.HotelId == hotelId)
                .ExecuteDeleteAsync(cancellationToken);
            if (removed == 0)
            {
                return Result.Failure(ErrorType.NotFound, "There is no such invitation.");
            }

            _audit.Record(actor.UserId, AuditActions.InvitationRevoked, AuditTargets.Invitation, invitationId, hotelId);
            await _context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        public async Task<Result<InvitationPreviewDto>> PreviewAsync(
            string token, Guid userId, CancellationToken cancellationToken)
        {
            var invitation = await MineAsync(token, userId, cancellationToken);
            if (invitation == null)
            {
                return Result<InvitationPreviewDto>.Failure(ErrorType.NotFound, "There is no such invitation.");
            }

            var hotel = await _context.Hotels
                .Where(h => h.Id == invitation.HotelId)
                .Select(h => new { h.Name, h.City })
                .FirstAsync(cancellationToken);
            return Result<InvitationPreviewDto>.Success(new InvitationPreviewDto
            {
                HotelName = hotel.Name,
                City = hotel.City,
                Role = invitation.Role,
                ExpiresAt = invitation.ExpiresAt
            });
        }

        public async Task<Result<AcceptedInvitationDto>> AcceptAsync(
            string token, Guid userId, CancellationToken cancellationToken)
        {
            var found = await MineAsync(token, userId, cancellationToken);
            if (found == null)
            {
                return Result<AcceptedInvitationDto>.Failure(ErrorType.NotFound, "There is no such invitation.");
            }

            // Having the link and an account with this address is not proof of owning the mailbox.
            if (!await _context.IsEmailConfirmedAsync(userId, cancellationToken))
            {
                return Result<AcceptedInvitationDto>.Failure(
                    ErrorType.Forbidden, EmailNotConfirmed.Message, EmailNotConfirmed.Details);
            }

            await using var transaction = await _context.LockTeamAsync(found.HotelId, cancellationToken);
            // Read again under the lock: it may have been revoked or used in the meantime.
            var invitation = await MineAsync(token, userId, cancellationToken);
            if (invitation == null)
            {
                return Result<AcceptedInvitationDto>.Failure(ErrorType.NotFound, "There is no such invitation.");
            }

            bool isMember = await _context.HotelMembers
                .AnyAsync(m => m.HotelId == invitation.HotelId && m.UserId == userId, cancellationToken);
            if (!isMember)
            {
                _context.HotelMembers.Add(
                    new HotelMember { HotelId = invitation.HotelId, UserId = userId, Role = invitation.Role });
                await _context.SaveChangesAsync(cancellationToken);
            }

            _audit.Record(
                userId, AuditActions.InvitationAccepted, AuditTargets.Invitation, invitation.Id, invitation.HotelId,
                invitation.Role.ToString());
            await _context.SaveChangesAsync(cancellationToken);
            // One use only.
            await _context.HotelInvitations
                .Where(i => i.Id == invitation.Id)
                .ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<AcceptedInvitationDto>.Success(new AcceptedInvitationDto { HotelId = invitation.HotelId });
        }

        // The invitation, only if the token is right, it has not expired and it was sent to this account.
        // All three look the same from outside.
        private async Task<HotelInvitation?> MineAsync(string token, Guid userId, CancellationToken cancellationToken)
        {
            var hash = Hash(token);
            var now = _time.GetUtcNow();
            return await _context.HotelInvitations
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.TokenHash == hash && i.ExpiresAt > now
                    && _context.Users.Any(u => u.Id == userId && u.Email == i.Email), cancellationToken);
        }

        private static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
