using CollegeMS.Data;
using CollegeMS.Models;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig;

namespace CollegeMS.Services.AI;

public interface IAiKnowledgeService
{
    Task<(bool Success, string Message, int ChunksCount)> ProcessAndIndexPdfAsync(Stream pdfStream, string fileName, string title, string category, string? uploadedByUserId);
    Task<List<AiKnowledgeChunk>> SearchRelevantChunksAsync(string query, string? category = null, int limit = 4);
    Task<bool> DeleteDocumentAsync(int documentId);
}

public class AiKnowledgeService : IAiKnowledgeService
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public AiKnowledgeService(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public async Task<(bool Success, string Message, int ChunksCount)> ProcessAndIndexPdfAsync(
        Stream pdfStream, string fileName, string title, string category, string? uploadedByUserId)
    {
        try
        {
            var folder = Path.Combine(_env.WebRootPath, "uploads", "knowledge_base");
            Directory.CreateDirectory(folder);

            var safeFileName = $"{Guid.NewGuid():N}_{Path.GetFileName(fileName)}";
            var filePath = Path.Combine(folder, safeFileName);

            using (var fileOut = new FileStream(filePath, FileMode.Create))
            {
                await pdfStream.CopyToAsync(fileOut);
            }

            var fullTextList = new List<string>();

            using (var document = PdfDocument.Open(filePath))
            {
                foreach (var page in document.GetPages())
                {
                    var text = page.Text;
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        fullTextList.Add(text);
                    }
                }
            }

            if (fullTextList.Count == 0)
            {
                return (false, "Could not extract any readable text from this PDF file (it may be a scanned image).", 0);
            }

            var docRecord = new AiKnowledgeDocument
            {
                Title = title,
                Category = category,
                FileName = fileName,
                FilePath = $"/uploads/knowledge_base/{safeFileName}",
                ContentType = "application/pdf",
                FileSizeBytes = new FileInfo(filePath).Length,
                IsActive = true,
                UploadedByUserId = uploadedByUserId
            };

            _db.AiKnowledgeDocuments.Add(docRecord);
            await _db.SaveChangesAsync();

            // Chunk the text into segments of ~300 words
            var chunks = new List<AiKnowledgeChunk>();
            int chunkIndex = 0;

            foreach (var pageText in fullTextList)
            {
                var words = pageText.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < words.Length; i += 250)
                {
                    var chunkWords = words.Skip(i).Take(250).ToArray();
                    var content = string.Join(" ", chunkWords).Trim();
                    if (content.Length > 20)
                    {
                        chunks.Add(new AiKnowledgeChunk
                        {
                            DocumentId = docRecord.Id,
                            ChunkIndex = chunkIndex++,
                            Content = content,
                            WordCount = chunkWords.Length
                        });
                    }
                }
            }

            if (chunks.Count > 0)
            {
                _db.AiKnowledgeChunks.AddRange(chunks);
                docRecord.TotalChunks = chunks.Count;
                await _db.SaveChangesAsync();
            }

            return (true, $"Successfully processed {chunks.Count} chunks from '{title}'.", chunks.Count);
        }
        catch (Exception ex)
        {
            return (false, $"Error processing PDF: {ex.Message}", 0);
        }
    }

    public async Task<List<AiKnowledgeChunk>> SearchRelevantChunksAsync(string query, string? category = null, int limit = 4)
    {
        if (string.IsNullOrWhiteSpace(query)) return new List<AiKnowledgeChunk>();

        var tokens = query.ToLowerInvariant()
            .Split(new[] { ' ', '?', '!', ',', '.', ';', ':', '-', '(', ')' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length > 2)
            .Take(10)
            .ToList();

        if (tokens.Count == 0) return new List<AiKnowledgeChunk>();

        var baseQuery = _db.AiKnowledgeChunks
            .Include(c => c.Document)
            .Where(c => c.Document != null && c.Document.IsActive);

        if (!string.IsNullOrWhiteSpace(category))
        {
            baseQuery = baseQuery.Where(c => c.Document!.Category.ToLower() == category.ToLower());
        }

        // Rank by matching keywords
        var candidateChunks = await baseQuery
            .OrderByDescending(c => c.Id)
            .Take(50)
            .ToListAsync();

        var ranked = candidateChunks
            .Select(c =>
            {
                var textLower = c.Content.ToLowerInvariant();
                int score = tokens.Count(t => textLower.Contains(t));
                return new { Chunk = c, Score = score };
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(limit)
            .Select(x => x.Chunk)
            .ToList();

        return ranked;
    }

    public async Task<bool> DeleteDocumentAsync(int documentId)
    {
        var doc = await _db.AiKnowledgeDocuments.FindAsync(documentId);
        if (doc == null) return false;

        var chunks = await _db.AiKnowledgeChunks.Where(c => c.DocumentId == documentId).ToListAsync();
        _db.AiKnowledgeChunks.RemoveRange(chunks);
        _db.AiKnowledgeDocuments.Remove(doc);
        await _db.SaveChangesAsync();
        return true;
    }
}
