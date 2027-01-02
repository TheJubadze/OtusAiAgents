namespace PrReviewAgent.PullRequests;

record PullRequest(int Number, string Title, string Description, string Commit,
    int FilesTotal, bool HasMoreFiles, IReadOnlyList<ChangedFile> Files);
