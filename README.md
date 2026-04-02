# RAG Studio

A Retrieval-Augmented Generation (RAG) application built with ASP.NET Core that enables intelligent document processing and AI-powered question answering.

## Features

- **Document Management**: Upload, process, and manage documents
- **Vector Embeddings**: Convert documents into embeddings using HuggingFace
- **Semantic Search**: Search documents semantically using vector similarity
- **AI Chat**: Ask questions and get context-aware answers using Groq LLM
- **Chat Sessions**: Maintain conversation history and sessions
- **Document Chunking**: Intelligent chunking for better retrieval

## Tech Stack

- **Backend**: ASP.NET Core 8.0
- **Database**: PostgreSQL with pgvector extension
- **LLM**: Groq API
- **Embeddings**: HuggingFace API
- **ORM**: Entity Framework Core
- **API**: RESTful endpoints

## Prerequisites

- .NET 8.0 SDK
- PostgreSQL 12+ with pgvector extension
- Groq API Key
- HuggingFace API Key

## Setup

### 1. Clone and Install Dependencies

```bash
git clone <repository-url>
cd Rag\ Studio
cd rag_studio
dotnet restore
```

### 2. Configure Environment

Copy the example configuration file:

```bash
cp appsettings.json.example appsettings.json
```

Edit `appsettings.json` and add your credentials:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=ragstudio;Username=postgres;Password=YOUR_PASSWORD"
  },
  "Groq": {
    "ApiKey": "YOUR_GROQ_API_KEY"
  },
  "HuggingFace": {
    "ApiKey": "YOUR_HUGGINGFACE_API_KEY"
  }
}
```

### 3. Setup Database

```bash
# Create database and run migrations
dotnet ef database update
```

### 4. Run the Application

```bash
dotnet run
```

The API will be available at:
- HTTPS: `https://localhost:7157`
- HTTP: `http://localhost:5022`

## API Endpoints

### Chat
- `GET /api/v1/chat/sessions` - Get all chat sessions
- `POST /api/v1/chat/sessions` - Create a new chat session
- `GET /api/v1/chat/sessions/{sessionId}/messages` - Get session messages
- `POST /api/v1/chat/sessions/{sessionId}/ask` - Ask a question and get response
- `POST /api/v1/chat/sessions/{sessionId}/ask/stream` - Ask a question with streaming response (Server-Sent Events)

### Documents
- `GET /api/v1/documents` - List all documents
- `GET /api/v1/documents/{id}` - Get document details
- `POST /api/v1/documents` - Upload a document (max 10 MB)
- `DELETE /api/v1/documents/{id}` - Delete a document

## Project Structure

```
rag_studio/
├── Controllers/          # API endpoints
├── Services/            # Business logic
├── Data/               # Database context
├── Entities/           # Domain models
├── Dtos/               # Data transfer objects
├── Exceptions/         # Custom exceptions
├── BackgroundServices/ # Background tasks
└── Migrations/         # EF Core migrations
```

## Key Services

- **ChatService**: Handles chat interactions and LLM calls
- **DocumentService**: Manages document operations
- **EmbeddingService**: Generates and manages vector embeddings
- **SearchService**: Performs semantic search
- **ChunkingService**: Chunks documents for processing
- **DocumentProcessor**: Background service for document processing

## Environment Variables

Configure these in `appsettings.json`:

- `ConnectionStrings:DefaultConnection` - PostgreSQL connection string
- `Groq:ApiKey` - Groq API key for LLM
- `HuggingFace:ApiKey` - HuggingFace API key for embeddings

## Development

### Running Tests

```bash
dotnet test
```

### Database Migrations

Create a new migration:
```bash
dotnet ef migrations add MigrationName
```

Update database:
```bash
dotnet ef database update
```

## License

MIT License

## Contributing

1. Fork the repository
2. Create a feature branch
3. Commit your changes
4. Push to the branch
5. Create a Pull Request
