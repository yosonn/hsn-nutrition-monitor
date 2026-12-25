namespace WEB_HSN.Models.Common;

public class SubItsmDialogModel<T> where T : class
{
    public T? Data { get; set; }
    public RequestAuthInfo? AuthInfo { get; set; }
}
