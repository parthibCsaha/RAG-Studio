

using rag_studio.Entities;
using Microsoft.EntityFrameworkCore;

namespace rag_studio.Data;


public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();
    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<Document>(e =>
        {
           e.ToTable("documents");
           e.HasKey(d => d.Id);
           e.Property(d => d.Title).IsRequired().HasMaxLength(255);
           e.Property(d => d.Status).HasDefaultValue("Pending");
        });

        modelBuilder.Entity<DocumentChunk>(e =>
        {
            e.ToTable("document_chunks");
            e.HasKey(c => c.Id);
 
            // vector(384) column — 384 is the dimension of all-MiniLM-L6-v2 embeddings
            e.Property(c => c.Embedding).HasColumnType("vector(384)");
 
            e.HasOne(c => c.Document)
                .WithMany(d => d.Chunks)
                .HasForeignKey(c => c.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
 
            // Index for fast cosine similarity search
            // IVFFlat partitions the vector space into clusters for approximate KNN
            e.HasIndex(c => c.DocumentId);
        });

        modelBuilder.Entity<ChatSession>(e =>
        {
            e.ToTable("chat_sessions");
            e.HasKey(s => s.Id);
        });
 
        modelBuilder.Entity<ChatMessage>(e =>
        {
            e.ToTable("chat_messages");
            e.HasKey(m => m.Id);
 
            e.HasOne(m => m.Session)
                .WithMany(s => s.Messages)
                .HasForeignKey(m => m.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
 
            e.HasIndex(m => m.SessionId);
        });

    }

}

