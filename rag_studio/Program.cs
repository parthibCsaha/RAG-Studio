using System.Threading.Channels;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using rag_studio.BackgroundServices;
using rag_studio.Data;
using rag_studio.Exceptions;
using rag_studio.Services;

var builder = WebApplication.CreateBuilder(args);

// ── 1. Database (Postgres + pgvector) ────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        o => o.UseVector()  // enable pgvector support in EF Core
    ));

// ── 2. Channel<int> — the producer-consumer queue ────────────────────────────
// Singleton so both DocumentService (writer) and DocumentProcessor (reader)
// share the SAME channel instance
builder.Services.AddSingleton(Channel.CreateUnbounded<int>(new UnboundedChannelOptions
{
    SingleReader = true,  // only DocumentProcessor reads
    SingleWriter = false  // multiple requests can enqueue at once
}));

// ── 3. HTTP Clients ───────────────────────────────────────────────────────────
builder.Services.AddHttpClient<EmbeddingService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60); // HuggingFace can be slow on cold start
});

builder.Services.AddHttpClient<GroqService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(120); // streaming responses can be long
});

// ── 4. Services ───────────────────────────────────────────────────────────────
builder.Services.AddScoped<ChunkingService>();
builder.Services.AddScoped<DocumentService>();
builder.Services.AddScoped<SearchService>();
builder.Services.AddScoped<ChatService>();

// ── 5. Background Service ─────────────────────────────────────────────────────
// IHostedService — runs for the app's entire lifetime
// Reads from Channel<int>, processes documents one by one
builder.Services.AddHostedService<DocumentProcessor>();

// ── 6. Controllers + Swagger ──────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title       = "RAG Studio API",
        Version     = "v1",
        Description = "Upload documents, ask questions, get AI answers with citations. Free tier: Groq + HuggingFace."
    });
});

// ── 7. CORS (for frontend) ────────────────────────────────────────────────────
builder.Services.AddCors(opt => opt.AddPolicy("AllowAll", p =>
    p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

// ── 8. Global Exception Handler ───────────────────────────────────────────────
builder.Services.AddExceptionHandler(opt =>
{
    opt.ExceptionHandler = async context =>
    {
        var ex     = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Unhandled exception at {Path}", context.Request.Path);
 
        var (status, title) = ex switch
        {
            NotFoundException        => (404, "Not Found"),
            BadRequestException      => (400, "Bad Request"),
            DocumentNotReadyException=> (400, "Document Not Ready"),
            ExternalApiException     => (502, "External API Error"),
            _                        => (500, "Internal Server Error")
        };
 
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status   = status,
            Title    = title,
            Detail   = ex?.Message,
            Instance = context.Request.Path
        });
    };
});

builder.Services.AddProblemDetails();


var app = builder.Build();

app.UseExceptionHandler();
app.UseCors("AllowAll");
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();

// ── Auto-migrate on startup ───────────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
