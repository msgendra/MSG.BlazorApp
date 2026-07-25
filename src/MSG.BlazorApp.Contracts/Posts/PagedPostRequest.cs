namespace MSG.BlazorApp.Contracts.Posts;

public class PagedPostRequest
{
    public int Page { get; set; }
    public int PageSize { get; set; } = 25;
    public string? SortLabel { get; set; }
    public bool SortAscending { get; set; } = true;
    public string? Search { get; set; }
    public bool ActiveOnly { get; set; }
}
