using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NotesApp.Models
{
    public class Note : INotifyPropertyChanged
    {
        private string _title = "Untitled Note";
        private string _content = string.Empty;
        private DateTime _updatedAt = DateTime.Now;

        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string Title
        {
            get => _title;
            set => SetField(ref _title, string.IsNullOrWhiteSpace(value) ? "Untitled Note" : value);
        }

        public string Content
        {
            get => _content;
            set => SetField(ref _content, value);
        }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt
        {
            get => _updatedAt;
            set => SetField(ref _updatedAt, value);
        }

        public string Preview
        {
            get
            {
                var snippet = (Content ?? string.Empty)
                    .Replace("\r", " ")
                    .Replace("\n", " ")
                    .Trim();
                return snippet.Length > 80 ? snippet[..80] + "…" : snippet;
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value)) return;
            field = value;
            OnPropertyChanged(propertyName);
            if (propertyName == nameof(Content))
                OnPropertyChanged(nameof(Preview));
        }
    }
}
