using HotelNoSQL.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelNoSQL.Infrastructure.Configurations;

public class ChiTietDichVuConfiguration : IEntityTypeConfiguration<ChiTietDichVu>
{
    public void Configure(EntityTypeBuilder<ChiTietDichVu> entity)
    {
        entity.HasKey(x => x.MaCTDV);
        entity.Property(x => x.MaCTDV).HasMaxLength(10).IsUnicode(false);

        entity.Property(x => x.MaDV).HasMaxLength(10).IsUnicode(false).IsRequired();
        entity.Property(x => x.TieuDe).HasMaxLength(100).IsRequired();
        entity.Property(x => x.NoiDung).HasMaxLength(500).IsRequired();
        entity.Property(x => x.ThuTu).IsRequired().HasDefaultValue(0);
        entity.Property(x => x.ConHienThi).IsRequired().HasDefaultValue(true);

        entity.HasIndex(x => new { x.MaDV, x.TieuDe }).IsUnique();

        entity.HasOne(x => x.DichVu)
            .WithMany(x => x.ChiTietDichVus)
            .HasForeignKey(x => x.MaDV)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
