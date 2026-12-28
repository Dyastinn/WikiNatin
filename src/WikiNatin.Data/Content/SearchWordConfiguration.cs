using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class SearchWordConfiguration : IEntityTypeConfiguration<SearchWord>
{
    public void Configure(EntityTypeBuilder<SearchWord> word)
    {
        word.ToTable("search_words");
        word.HasKey(w => w.Word);
        word.Property(w => w.Letters).HasComputedColumnSql("replace(word, '-', '')", stored: true);

        // Made of pieces of three letters: finds words that look alike without reading the whole list.
        word.HasIndex(w => w.Letters).HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}
