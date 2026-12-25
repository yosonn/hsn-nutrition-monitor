namespace API_HSN.Models
{
    public class PaginationInfo
    {
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
    }

    public class PaginatedResponse
    {
        public int Status { get; set; } = 1;
        public string Description { get; set; } = "Success";
        public List<object>? Results { get; set; }
        public string? Error { get; set; }
        public PaginationInfo? Pagination { get; set; }
    }
}
