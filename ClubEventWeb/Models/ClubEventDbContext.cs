using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace ClubEventWeb.Models;

public partial class ClubEventDbContext : DbContext
{
    public ClubEventDbContext()
    {
    }

    public ClubEventDbContext(DbContextOptions<ClubEventDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Attendee> Attendees { get; set; }

    public virtual DbSet<Event> Events { get; set; }

    public virtual DbSet<ClubPost> ClubPosts { get; set; }

    public virtual DbSet<ClubPostComment> ClubPostComments { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Attendee>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Attendee__3214EC07BCF3F325");

            entity.Property(e => e.CheckInTime).HasColumnType("datetime");
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.RegistrationDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.StudentId).HasMaxLength(20);
            entity.Property(e => e.IsWaitlisted).HasDefaultValue(false);
            entity.Property(e => e.IsCancelled).HasDefaultValue(false);
            entity.Property(e => e.CheckInToken).HasMaxLength(32);
            entity.HasIndex(e => e.CheckInToken).IsUnique().HasFilter("[CheckInToken] IS NOT NULL");

            entity.HasOne(d => d.Event).WithMany(p => p.Attendees)
                .HasForeignKey(d => d.EventId)
                .HasConstraintName("FK_Attendees_Events");
        });

        modelBuilder.Entity<Event>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Events__3214EC07B3A3802F");

            entity.Property(e => e.EventDate).HasColumnType("datetime");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Title).HasMaxLength(200);
        });

        modelBuilder.Entity<ClubPost>(entity =>
        {
            entity.Property(post => post.Title).HasMaxLength(160).IsRequired();
            entity.Property(post => post.Content).HasMaxLength(10000).IsRequired();
            entity.Property(post => post.AuthorUserId).HasMaxLength(450).IsRequired();
            entity.Property(post => post.AuthorDisplayName).HasMaxLength(256).IsRequired();
            entity.Property(post => post.CreatedAt).HasColumnType("datetime2");
            entity.Property(post => post.UpdatedAt).HasColumnType("datetime2");
            entity.HasIndex(post => post.CreatedAt);
            entity.HasMany(post => post.Comments)
                .WithOne(comment => comment.Post)
                .HasForeignKey(comment => comment.PostId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ClubPostComment>(entity =>
        {
            entity.Property(comment => comment.Content).HasMaxLength(3000).IsRequired();
            entity.Property(comment => comment.AuthorUserId).HasMaxLength(450).IsRequired();
            entity.Property(comment => comment.AuthorDisplayName).HasMaxLength(256).IsRequired();
            entity.Property(comment => comment.CreatedAt).HasColumnType("datetime2");
            entity.Property(comment => comment.UpdatedAt).HasColumnType("datetime2");
            entity.HasIndex(comment => new { comment.PostId, comment.CreatedAt });
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
