using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> comment)
    {
        comment.ToTable("comments");
        comment.Property(c => c.Text).HasMaxLength(2000);
        comment.HasOne(c => c.Author).WithMany().HasForeignKey(c => c.AuthorId).HasConstraintName("fk_comments_users_author_id");

        comment.HasOne(c => c.ReplyTo).WithMany(c => c.Replies).HasForeignKey(c => c.ReplyToId);

        // Lists the comments of a page, the newest first.
        comment.HasIndex(c => new { c.NodeId, c.Id });
        comment.HasQueryFilter(c => c.DeletedAt == null && c.Node.DeletedAt == null && c.Node.Space.DeletedAt == null);
    }
}
