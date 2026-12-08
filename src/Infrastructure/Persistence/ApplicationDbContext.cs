using Application.Common.Interfaces;
using Domain.Common;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Collections.Generic;
using System.Text;

namespace Infrastructure.Persistence
{
    public class ApplicationDbContext : DbContext, IApplicationDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }
        // Khai báo các DbSet đại diện cho 5 bảng trong SQL Server
        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<UserRole> UserRoles => Set<UserRole>();
        public DbSet<Department> Departments => Set<Department>();
        public DbSet<DocumentStation> Stations => Set<DocumentStation>();
        public DbSet<Document> Documents => Set<Document>();
        public DbSet<DocumentApprovalHistory> DocumentApprovalHistories => Set<DocumentApprovalHistory>();
        public DbSet<DocumentPermission> DocumentPermissions => Set<DocumentPermission>();
        public DbSet<QrReceptionSession> QrReceptionSessions => Set<QrReceptionSession>();
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        
        {
            base.OnModelCreating(modelBuilder);
            // 1. Cấu hình bảng trung gian UserRoles (Khóa chính kép: UserId + RoleId)
            modelBuilder.Entity<UserRole>(entity =>
            {
                entity.ToTable("UserRoles");
                entity.HasKey(ur => new { ur.UserId, ur.RoleId });
                entity.HasOne(ur => ur.User)
                      .WithMany(u => u.UserRoles)
                      .HasForeignKey(ur => ur.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(ur => ur.Role)
                      .WithMany(r => r.UserRoles)
                      .HasForeignKey(ur => ur.RoleId)
                      .OnDelete(DeleteBehavior.Cascade);
            });
            // 2. Cấu hình bảng Users
            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(u => u.Id);
                entity.HasIndex(u => u.Email).IsUnique(); // Email không được trùng lặp
                entity.Property(u => u.Email).IsRequired().HasMaxLength(150);
                entity.Property(u => u.FullName).IsRequired().HasMaxLength(150);
                entity.HasOne(u => u.Department)
                      .WithMany(d => d.Users)
                      .HasForeignKey(u => u.DepartmentId)
                      .OnDelete(DeleteBehavior.SetNull); // Nếu xóa phòng ban thì User không bị xóa mất
            });
            // 3. Cấu hình bảng Roles
            modelBuilder.Entity<Role>(entity =>
            {
                entity.ToTable("Roles");
                entity.HasKey(r => r.Id);
                entity.HasIndex(r => r.Name).IsUnique();
                entity.Property(r => r.Name).IsRequired().HasMaxLength(50);
            });
            // 4. Cấu hình bảng Departments
            modelBuilder.Entity<Department>(entity =>
            {
                entity.ToTable("Departments");
                entity.HasKey(d => d.Id);
                entity.HasIndex(d => d.Code).IsUnique(); // Mã phòng ban là duy nhất
                entity.Property(d => d.Code).IsRequired().HasMaxLength(50);
                entity.Property(d => d.Name).IsRequired().HasMaxLength(200);
            });
            // 5. Cấu hình bảng Stations (Trạm tiếp nhận tài liệu)
            modelBuilder.Entity<DocumentStation>(entity =>
            {
                entity.ToTable("Stations");
                entity.HasKey(s => s.Id);
                entity.HasIndex(s => s.Code).IsUnique(); // Mã trạm là duy nhất
                entity.Property(s => s.Code).IsRequired().HasMaxLength(50);
                entity.Property(s => s.Name).IsRequired().HasMaxLength(200);
                entity.HasOne(s => s.Department)
                      .WithMany(d => d.Stations)
                      .HasForeignKey(s => s.DepartmentId)
                      .OnDelete(DeleteBehavior.Restrict);
            });
            // Cấu hình bảng tài liệu (Document)
            modelBuilder.Entity<Document>(entity =>
            {
                entity.HasIndex(e => e.Code).IsUnique(false); // Cho phép trùng mã nếu cần lưu nháp/phiên bản, đánh index để tra cứu nhanh
                entity.HasIndex(e => new { e.DepartmentId, e.Status }); // Tăng tốc lọc tài liệu theo khoa/phòng ban và trạng thái

                entity.HasOne(e => e.Department)
                    .WithMany()
                    .HasForeignKey(e => e.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict); // Chặn xóa khoa/phòng ban nếu vẫn còn tài liệu thuộc về nó

                entity.HasOne(e => e.Station)
                    .WithMany()
                    .HasForeignKey(e => e.StationId)
                    .OnDelete(DeleteBehavior.SetNull); // Khi xóa trạm tiếp nhận, giữ tài liệu và đặt StationId về null
            });

            // Cấu hình lịch sử phê duyệt tài liệu (DocumentApprovalHistory)
            modelBuilder.Entity<DocumentApprovalHistory>(entity =>
            {
                entity.HasIndex(e => new { e.DocumentId, e.ActionAt }); // Tra cứu lịch sử thao tác của từng tài liệu theo thời gian

                entity.HasOne(e => e.Document)
                    .WithMany()
                    .HasForeignKey(e => e.DocumentId)
                    .OnDelete(DeleteBehavior.Cascade); // Xóa tài liệu thì xóa luôn lịch sử duyệt gắn với tài liệu đó
            });

            // Cấu hình phân quyền tài liệu theo user, role và department (DocumentPermission)
            modelBuilder.Entity<DocumentPermission>(entity =>
            {
                entity.HasIndex(e => new { e.DocumentId, e.PermissionType }); // Tra cứu nhanh quyền theo tài liệu và loại quyền

                entity.HasOne(e => e.Document)
                    .WithMany()
                    .HasForeignKey(e => e.DocumentId)
                    .OnDelete(DeleteBehavior.Cascade); // Xóa tài liệu thì xóa các bản ghi phân quyền của tài liệu đó

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict); // Tránh xung đột cascade khi xóa User

                entity.HasOne(e => e.Role)
                    .WithMany()
                    .HasForeignKey(e => e.RoleId)
                    .OnDelete(DeleteBehavior.Restrict); // Tránh xung đột cascade khi xóa Role

                entity.HasOne(e => e.Department)
                    .WithMany()
                    .HasForeignKey(e => e.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict); // Tránh xung đột cascade khi xóa Department
            });

            // Cấu hình phiên tiếp nhận qua mã QR (QrReceptionSession)
            modelBuilder.Entity<QrReceptionSession>(entity =>
            {
                entity.HasIndex(e => e.SessionCode).IsUnique(); // Đảm bảo mã phiên QR là duy nhất
                entity.HasIndex(e => new { e.StationId, e.Status }); // Lọc nhanh phiên QR theo trạm và trạng thái

                entity.HasOne(e => e.Station)
                    .WithMany()
                    .HasForeignKey(e => e.StationId)
                    .OnDelete(DeleteBehavior.Restrict); // Không xóa trạm nếu đang có phiên tiếp nhận QR

                entity.HasOne(e => e.Document)
                    .WithMany()
                    .HasForeignKey(e => e.DocumentId)
                    .OnDelete(DeleteBehavior.SetNull); // Gỡ liên kết tài liệu nếu tài liệu bị xóa, giữ lại phiên QR
            });

            // Cấu hình thông báo người dùng (Notification)
            modelBuilder.Entity<Notification>(entity =>
            {
                entity.HasIndex(e => new { e.RecipientUserId, e.IsRead }); // Tối ưu lấy danh sách thông báo đã đọc/chưa đọc theo người nhận

                entity.HasOne(e => e.RecipientUser)
                    .WithMany()
                    .HasForeignKey(e => e.RecipientUserId)
                    .OnDelete(DeleteBehavior.Cascade); // Xóa người dùng thì xóa thông báo của người dùng đó
            });

            // Cấu hình nhật ký hoạt động hệ thống & nghiệp vụ (AuditLog)
            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasIndex(e => new { e.EntityName, e.EntityId, e.OccurredAt }); // Tra cứu lịch sử theo đối tượng và thời điểm
                entity.HasIndex(e => new { e.ActorUserId, e.OccurredAt }); // Tra cứu nhật ký hoạt động theo người thực hiện
            });
        }
        // Tự động cập nhật CreatedAt và UpdatedAt mỗi khi gọi SaveChanges
        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            foreach (var entry in ChangeTracker.Entries<AuditableEntity<Guid>>())
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        entry.Entity.CreatedAt = DateTime.UtcNow;
                        break;
                    case EntityState.Modified:
                        entry.Entity.UpdatedAt = DateTime.UtcNow;
                        break;
                }
            }
            return base.SaveChangesAsync(cancellationToken);
        }
    }
}
