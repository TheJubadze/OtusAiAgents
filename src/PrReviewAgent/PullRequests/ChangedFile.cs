namespace PrReviewAgent.PullRequests;

record ChangedFile(string Path, string Change, int Added, int Deleted, string? Diff);
