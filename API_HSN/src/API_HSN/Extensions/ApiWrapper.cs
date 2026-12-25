using ResponseModel;
using System.Diagnostics;

namespace API_HSN.Extensions
{
    public static class ApiWrapper
    {
        public static async Task<ResponseModel<T>> Handle<T>(Func<Task<ResponseModel<T>>> func)
        {
            try
            {
                return await func();
            }
            catch (Exception error)
            {
                Activity.Current?.SetStatus(ActivityStatusCode.Error);
                Activity.Current?.SetTag("error.type", error.GetType().Name);
                return new ResponseModel<T>
                {
                    Status = ResponseStatus.Failed,
                    Description = "目前無法處理這項請求，請稍後再試。",
                    Results = null
                };
            }
        }
    }
}
