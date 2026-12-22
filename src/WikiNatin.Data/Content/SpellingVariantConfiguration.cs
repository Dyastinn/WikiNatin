using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class SpellingVariantConfiguration : IEntityTypeConfiguration<SpellingVariant>
{
    public void Configure(EntityTypeBuilder<SpellingVariant> variant) => variant.ToTable("spelling_variants");
}
