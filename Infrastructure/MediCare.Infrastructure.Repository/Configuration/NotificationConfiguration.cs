using MediCare.Core.Entity.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MediCare.Infrastructure.Repository.Configuration;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(notification => notification.NotificationId);

        builder.Property(notification => notification.UserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(notification => notification.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(notification => notification.Body)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(notification => notification.Url)
            .HasMaxLength(500);

        builder.Property(notification => notification.Icon)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(notification => notification.Tone)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(notification => notification.Category)
            .IsRequired()
            .HasMaxLength(50);

        builder.HasOne(notification => notification.User)
            .WithMany()
            .HasForeignKey(notification => notification.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The bell always reads "my newest rows" and counts "my unread rows",
        // so the index follows that shape.
        builder.HasIndex(notification => new { notification.UserId, notification.IsRead });

        builder.HasIndex(notification => new { notification.UserId, notification.CreationTime });
    }
}
