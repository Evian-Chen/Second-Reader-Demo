using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.UserBook;
using backend.Enums;

namespace backend.Dto.Book
{
    public class UploadUserBooksDto
    {
        public BookCondition BookCondition { get; set; }
        public List<PayMethod> SellerPayMethods { get; set; } = new List<PayMethod>();
        public List<DeliveryMethod> SellerDeliveryMethods { get; set; } = new List<DeliveryMethod>();
        [System.ComponentModel.DataAnnotations.Range(0, 1000000)]
        public int Price { get; set; }
        public UserBookStatus UserBookStatus { get; set; }

        // 書的細節
        public UserBookSummaryDto Book { get; set; } = null!;
    }

    /// <summary>上架結果：成功建立的書，以及被略過的項目與原因</summary>
    public class UploadUserBooksResultDto
    {
        public List<UserBookSummaryDto> Created { get; set; } = new();
        public List<SkippedUploadDto> Skipped { get; set; } = new();
    }

    public class SkippedUploadDto
    {
        public const string AlreadyListed = "ALREADY_LISTED";
        public const string DuplicateInRequest = "DUPLICATE_IN_REQUEST";

        public string ISBN { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }
}