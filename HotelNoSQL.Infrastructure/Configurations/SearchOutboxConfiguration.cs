using HotelNoSQL.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelNoSQL.Infrastructure.Configurations;

public class SearchOutboxConfiguration : IEntityTypeConfiguration<SearchOutbox>
{
    public void Configure(EntityTypeBuilder<SearchOutbox> entity)
    {
        entity.ToTable("SearchOutbox");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id).ValueGeneratedOnAdd();
        entity.Property(x => x.EntityType).HasMaxLength(20).IsUnicode(false).IsRequired();
        entity.Property(x => x.EntityId).HasMaxLength(20).IsUnicode(false).IsRequired();
        entity.Property(x => x.Operation).HasMaxLength(10).IsUnicode(false).IsRequired();
        entity.Property(x => x.LastError).HasMaxLength(500);
        // Chỉ mục lọc cho truy vấn "chưa xử lý" (khớp Database/05_NoSql_SearchOutbox.sql).
        entity.HasIndex(x => x.Id).HasDatabaseName("IX_SearchOutbox_ChuaXuLy").HasFilter("[ProcessedAt] IS NULL");
    }
}
