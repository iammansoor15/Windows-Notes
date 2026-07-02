using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NotesApp.Models;

namespace NotesApp.Services
{
    public class NoteStorageService
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        public string NotesDirectory { get; }

        public NoteStorageService()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            NotesDirectory = Path.Combine(appData, "NotesApp", "Notes");
            Directory.CreateDirectory(NotesDirectory);
        }

        public List<Note> LoadAll()
        {
            var notes = new List<Note>();
            foreach (var file in Directory.EnumerateFiles(NotesDirectory, "*.json"))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var record = JsonSerializer.Deserialize<NoteRecord>(json);
                    if (record == null) continue;

                    notes.Add(new Note
                    {
                        Id = record.Id,
                        Title = record.Title,
                        Content = record.Content,
                        CreatedAt = record.CreatedAt,
                        UpdatedAt = record.UpdatedAt
                    });
                }
                catch (JsonException)
                {
                    // Skip unreadable/corrupted note files rather than crashing startup.
                }
            }

            return notes.OrderByDescending(n => n.UpdatedAt).ToList();
        }

        public void Save(Note note)
        {
            note.UpdatedAt = DateTime.Now;
            var record = new NoteRecord
            {
                Id = note.Id,
                Title = note.Title,
                Content = note.Content,
                CreatedAt = note.CreatedAt,
                UpdatedAt = note.UpdatedAt
            };

            var path = GetPath(note.Id);
            var json = JsonSerializer.Serialize(record, JsonOptions);
            File.WriteAllText(path, json);
        }

        public void Delete(Note note)
        {
            var path = GetPath(note.Id);
            if (File.Exists(path)) File.Delete(path);
        }

        private string GetPath(string id) => Path.Combine(NotesDirectory, id + ".json");

        private class NoteRecord
        {
            public string Id { get; set; } = string.Empty;
            public string Title { get; set; } = string.Empty;
            public string Content { get; set; } = string.Empty;
            public DateTime CreatedAt { get; set; }
            public DateTime UpdatedAt { get; set; }
        }
    }
}
