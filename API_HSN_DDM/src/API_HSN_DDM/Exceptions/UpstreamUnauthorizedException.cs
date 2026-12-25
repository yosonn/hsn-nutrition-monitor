namespace API_HSN_DDM.Exceptions
{
    public class UpstreamUnauthorizedException : Exception
    {
        public UpstreamUnauthorizedException() : base("上游服務回傳 401 Unauthorized") { }
    }
}
