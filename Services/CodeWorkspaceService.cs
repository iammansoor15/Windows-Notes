using System;
using System.IO;

namespace NotesApp.Services
{
    /// <summary>
    /// Persists the sidebar "Code" workspace — a standalone code area independent of any
    /// note (intended to grow IDE-like features later). Stored as a single plain-text file.
    /// </summary>
    public class CodeWorkspaceService
    {
        private readonly string _path;

        public CodeWorkspaceService()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var dir = Path.Combine(appData, "NotesApp");
            Directory.CreateDirectory(dir);
            _path = Path.Combine(dir, "workspace.code");
        }

        public string Load()
        {
            try
            {
                return File.Exists(_path) ? File.ReadAllText(_path) : string.Empty;
            }
            catch (IOException)
            {
                return string.Empty;
            }
        }

        public void Save(string code) => File.WriteAllText(_path, code);
    }
}
