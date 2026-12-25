using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using booking.Common;
using booking.Entities;
using booking.Services.Email;

namespace booking.Data
{
    public class AppDbContext : IdentityUserContext<User, Guid>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Booking> Bookings => Set<Booking>();
        public DbSet<Room> Rooms => Set<Room>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
        public DbSet<Hotel> Hotels => Set<Hotel>();
        public DbSet<RoomType> RoomTypes => Set<RoomType>();
        public DbSet<PriceOverride> PriceOverrides => Set<PriceOverride>();
        public DbSet<InventoryDay> InventoryDays => Set<InventoryDay>();
        public DbSet<HotelMember> HotelMembers => Set<HotelMember>();
        public DbSet<HotelPhoto> HotelPhotos => Set<HotelPhoto>();
        public DbSet<HotelInvitation> HotelInvitations => Set<HotelInvitation>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();
        public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();
        public DbSet<EmailConfirmation> EmailConfirmations => Set<EmailConfirmation>();
        public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
        public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
        public DbSet<Review> Reviews => Set<Review>();
        public DbSet<Favorite> Favorites => Set<Favorite>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Column sizes come from the same constants as the DTO validation.
            modelBuilder.Entity<Hotel>(hotel =>
            {
                hotel.Property(h => h.Name).HasMaxLength(HotelLimits.NameMax);
                hotel.Property(h => h.Address).HasMaxLength(HotelLimits.AddressMax);
                hotel.Property(h => h.City).HasMaxLength(HotelLimits.CityMax);
                hotel.Property(h => h.Description).HasMaxLength(HotelLimits.DescriptionMax);
                hotel.Property(h => h.TimeZoneId).HasMaxLength(HotelLimits.TimeZoneMax).HasDefaultValue("UTC");
                hotel.Property(h => h.Status).HasConversion<string>().HasMaxLength(20);
                hotel.HasOne<User>().WithMany().HasForeignKey(h => h.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
            });
            modelBuilder.Entity<HotelPhoto>(photo =>
            {
                photo.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
                photo.Property(p => p.RowVersion).IsRowVersion();
                photo.HasOne(p => p.Hotel).WithMany().HasForeignKey(p => p.HotelId).OnDelete(DeleteBehavior.Cascade);
                photo.HasIndex(p => new { p.HotelId, p.Position });
                // For the moderation queue.
                photo.HasIndex(p => new { p.Status, p.CreatedAt });
            });
            modelBuilder.Entity<Payment>(payment =>
            {
                payment.Property(p => p.Provider).HasMaxLength(20);
                payment.Property(p => p.ProviderPaymentId).HasMaxLength(100);
                payment.Property(p => p.CheckoutUrl).HasMaxLength(500);
                payment.Property(p => p.Currency).HasMaxLength(3);
                payment.Property(p => p.Amount).HasPrecision(18, 2);
                payment.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
                payment.Property(p => p.RowVersion).IsRowVersion();
                payment.HasOne(p => p.Booking).WithMany().HasForeignKey(p => p.BookingId).OnDelete(DeleteBehavior.Restrict);
                payment.HasIndex(p => new { p.Provider, p.ProviderPaymentId }).IsUnique();
                // One payment per booking: a second one could charge the guest twice.
                payment.HasIndex(p => p.BookingId).IsUnique();
            });
            modelBuilder.Entity<WebhookEvent>(webhook =>
            {
                webhook.HasKey(w => new { w.Provider, w.EventId });
                webhook.Property(w => w.Provider).HasMaxLength(20);
                webhook.Property(w => w.EventId).HasMaxLength(100);
            });
            modelBuilder.Entity<EmailMessage>(message =>
            {
                message.Property(m => m.Recipient).HasMaxLength(UserLimits.EmailMax);
                message.Property(m => m.Kind).HasConversion<string>().HasMaxLength(30);
                message.Property(m => m.Subject).HasMaxLength(EmailLimits.SubjectMax);
                // For the daily limit per address.
                message.HasIndex(m => new { m.Recipient, m.Kind, m.CreatedAt });
                // For the sender: only what is still to be sent.
                message.HasIndex(m => m.NextAttemptAt)
                    .HasFilter("\"SentAt\" IS NULL AND \"FailedAt\" IS NULL");
            });
            modelBuilder.Entity<EmailConfirmation>(confirmation =>
            {
                confirmation.HasKey(c => c.UserId);
                confirmation.Property(c => c.TokenHash).HasMaxLength(64);
                confirmation.HasIndex(c => c.TokenHash).IsUnique();
                confirmation.HasOne<User>()
                    .WithOne()
                    .HasForeignKey<EmailConfirmation>(c => c.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<Favorite>(favorite =>
            {
                favorite.HasKey(f => new { f.UserId, f.HotelId });
                // The list of one user, newest first.
                favorite.HasIndex(f => new { f.UserId, f.CreatedAt });
                favorite.HasOne<User>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
                favorite.HasOne<Hotel>().WithMany().HasForeignKey(f => f.HotelId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<Review>(review =>
            {
                review.Property(r => r.Comment).HasMaxLength(ReviewLimits.CommentMax);
                // One review per stay, enforced here and not only by the service.
                review.HasIndex(r => r.BookingId).IsUnique();
                review.HasIndex(r => new { r.HotelId, r.CreatedAt });
                review.ToTable(t => t.HasCheckConstraint(
                    "CK_Reviews_Rating", $"\"Rating\" BETWEEN {ReviewLimits.RatingMin} AND {ReviewLimits.RatingMax}"));
                review.HasOne<Booking>().WithOne().HasForeignKey<Review>(r => r.BookingId).OnDelete(DeleteBehavior.Restrict);
                review.HasOne<Hotel>().WithMany().HasForeignKey(r => r.HotelId).OnDelete(DeleteBehavior.Restrict);
                review.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<AuditEntry>(entry =>
            {
                entry.Property(e => e.Action).HasMaxLength(50);
                entry.Property(e => e.TargetType).HasMaxLength(30);
                entry.Property(e => e.Details).HasMaxLength(AuditLimits.DetailsMax);
                // The newest first, for everyone, for one hotel and for one person.
                entry.HasIndex(e => e.At);
                entry.HasIndex(e => new { e.HotelId, e.At });
                entry.HasIndex(e => new { e.ActorUserId, e.At });
            });
            modelBuilder.Entity<PasswordReset>(reset =>
            {
                reset.HasKey(r => r.UserId);
                reset.Property(r => r.TokenHash).HasMaxLength(64);
                reset.HasIndex(r => r.TokenHash).IsUnique();
                reset.HasOne<User>()
                    .WithOne()
                    .HasForeignKey<PasswordReset>(r => r.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<HotelMember>(member =>
            {
                member.HasKey(m => new { m.HotelId, m.UserId });
                member.HasIndex(m => m.UserId);
                member.Property(m => m.Role).HasConversion<string>().HasMaxLength(20);
                member.HasOne(m => m.Hotel).WithMany().HasForeignKey(m => m.HotelId).OnDelete(DeleteBehavior.Cascade);
                member.HasOne(m => m.User).WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<HotelInvitation>(invitation =>
            {
                invitation.Property(i => i.Email).HasMaxLength(UserLimits.EmailMax);
                invitation.Property(i => i.Role).HasConversion<string>().HasMaxLength(20);
                invitation.Property(i => i.TokenHash).HasMaxLength(64);
                invitation.HasIndex(i => i.TokenHash).IsUnique();
                // One open invitation per person and hotel.
                invitation.HasIndex(i => new { i.HotelId, i.Email }).IsUnique();
                invitation.HasOne(i => i.Hotel).WithMany().HasForeignKey(i => i.HotelId).OnDelete(DeleteBehavior.Cascade);
                invitation.HasOne<User>().WithMany().HasForeignKey(i => i.InvitedByUserId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<RoomType>(roomType =>
            {
                roomType.Property(rt => rt.Name).HasMaxLength(RoomTypeLimits.NameMax);
                roomType.Property(rt => rt.Description).HasMaxLength(RoomTypeLimits.DescriptionMax);
            });
            modelBuilder.Entity<Room>()
                .Property(r => r.Number)
                .HasMaxLength(RoomLimits.NumberMax);

            // Identity's own tables, under names that match the rest of the schema.
            modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
            modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
            modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");

            modelBuilder.Entity<User>(user =>
            {
                user.Property(u => u.Name).HasMaxLength(UserLimits.NameMax);
                user.Property(u => u.Email).HasMaxLength(UserLimits.EmailMax).IsRequired();
                user.Property(u => u.NormalizedEmail).HasMaxLength(UserLimits.EmailMax);
                user.Property(u => u.UserName).HasMaxLength(UserLimits.EmailMax);
                user.Property(u => u.NormalizedUserName).HasMaxLength(UserLimits.EmailMax);
                user.HasIndex(u => u.Email).IsUnique();
                // The API lower-cases emails; the database refuses anything else, so a write that
                // skips the API cannot create an account that can never sign in.
                user.ToTable("Users", t => t.HasCheckConstraint("CK_Users_Email_Lowercase", "\"Email\" = lower(\"Email\")"));
            });

            modelBuilder.Entity<RefreshToken>(token =>
            {
                token.Property(t => t.TokenHash).HasMaxLength(64);
                token.HasIndex(t => t.TokenHash).IsUnique();
                token.HasIndex(t => t.FamilyId);
                token.HasIndex(t => t.UserId);
                token.HasOne<User>()
                    .WithMany()
                    .HasForeignKey(t => t.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<RoomType>()
                .HasIndex(rt => new { rt.HotelId, rt.Name })
                .IsUnique();
            modelBuilder.Entity<PriceOverride>()
                .HasIndex(po => new { po.RoomTypeId, po.Date })
                .IsUnique();
            modelBuilder.Entity<RoomType>()
                .Property(rt => rt.BasePrice)
                .HasPrecision(18, 2);
            modelBuilder.Entity<RoomType>()
                .Property(rt => rt.RowVersion)
                .IsRowVersion();
            modelBuilder.Entity<Booking>()
                .Property(b => b.RowVersion)
                .IsRowVersion();
            modelBuilder.Entity<Booking>()
                .Property(b => b.Status)
                .HasConversion<string>();
            modelBuilder.Entity<User>()
                .Property(u => u.Role)
                .HasConversion<string>();
            modelBuilder.Entity<Booking>()
                .Property(b => b.TotalPrice)
                .HasPrecision(18, 2);
            modelBuilder.Entity<PriceOverride>()
                .Property(po => po.Price)
                .HasPrecision(18, 2);
            modelBuilder.Entity<Booking>()
                .HasIndex(b => new { b.RoomTypeId, b.CheckIn, b.CheckOut });

            modelBuilder.Entity<Booking>()
                .HasOne(b => b.User)
                .WithMany(u => u.Bookings)
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Booking>()
                .HasOne(b => b.RoomType)
                .WithMany(rt => rt.Bookings)
                .HasForeignKey(b => b.RoomTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Booking>()
                .HasOne(b => b.Room)
                .WithMany(r => r.Bookings)
                .HasForeignKey(b => b.RoomId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<InventoryDay>(day =>
            {
                day.HasKey(d => new { d.RoomTypeId, d.Date });
                day.HasOne(d => d.RoomType)
                    .WithMany()
                    .HasForeignKey(d => d.RoomTypeId)
                    .OnDelete(DeleteBehavior.Cascade);
                // The last line of defence against overbooking.
                day.ToTable(t => t.HasCheckConstraint(
                    "CK_InventoryDays_NotOversold",
                    "\"Booked\" >= 0 AND \"Held\" >= 0 AND \"Booked\" + \"Held\" <= \"Total\""));
            });

            // Stated explicitly: the filtered index below would otherwise replace the foreign key index.
            modelBuilder.Entity<Booking>()
                .HasIndex(b => b.RoomId);
            // For the sweep that expires pending bookings.
            modelBuilder.Entity<Booking>()
                .HasIndex(b => b.HoldExpiresAt)
                .HasFilter("\"Status\" = 'Pending'");
            // One checked-in booking per room, whatever requests arrive at the same moment.
            modelBuilder.Entity<Booking>()
                .HasIndex(b => b.RoomId, "IX_Bookings_RoomId_CheckedIn")
                .IsUnique()
                .HasFilter("\"Status\" = 'CheckedIn'");
        }

    }
}
