using ResponseModel;
using WEB_HSN.Models.Common;

namespace WEB_HSN.Interfaces.Common;

public interface IApiService
{
    void SetRequestAuthInfo(RequestAuthInfo authInfo);

    Task<List<TViewModel>?> GetItemListAsync<TViewModel>();

    Task<ResponseModel<bool>?> AddItemAsync<TAddItemModel>(TAddItemModel requestDto);

    Task<ResponseModel<bool>?> UpdateItemAsync<TUpdateItemModel>(TUpdateItemModel requestDto);

    Task<ResponseModel<bool>?> DeleteItemAsync<TDeleteItemModel>(TDeleteItemModel requestDto);

    Task<ResponseModel<bool>?> BatchDeleteItemAsync<TBatchDeleteItemModel>(TBatchDeleteItemModel requestDto);
}
