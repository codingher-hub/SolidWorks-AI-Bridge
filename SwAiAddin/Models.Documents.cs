namespace SwAiAddin
{
    internal sealed class NewDocumentRequest
    {
        public string type { get; set; }
        public string template_path { get; set; }
    }

    internal sealed class OpenDocumentRequest
    {
        public string path { get; set; }
        public string configuration { get; set; }
        public bool read_only { get; set; }
        public bool lightweight { get; set; }
        public bool silent { get; set; } = true;
        public bool activate { get; set; } = true;
    }

    internal sealed class CloseDocumentRequest
    {
        public string name { get; set; }
        public string path { get; set; }
        public bool save { get; set; }
    }

    internal sealed class ActivateDocumentRequest
    {
        public string name { get; set; }
        public string path { get; set; }
    }
}
