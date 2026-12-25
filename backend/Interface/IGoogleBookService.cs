using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.GoogleBook;

namespace backend.Interface
{
    public interface IGoogleBookService
    {
        Task<GoogleBookResultDto?> GetByIsbnAsync(string isbn);
        /// <summary>以關鍵字（書名 / 作者）搜尋；只回傳有 ISBN 的書，查不到回空清單</summary>
        Task<List<GoogleBookResultDto>> SearchAsync(string keyword, int limit);
    }
}