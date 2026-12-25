using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.UserBook;
using backend.Enums;
using backend.Model;

namespace backend.Dto.Book
{
    public class UserBookListingDetailDto
    {
        public Guid UserBookId { get; set; }
        public BookCondition BookCondition { get; set; }
        public List<PayMethod> SellerPayMethods { get; set; } = new List<PayMethod>();
        public List<DeliveryMethod> SellerDeliveryMethods { get; set; } = new List<DeliveryMethod>();
        public int Price { get; set; }
        public UserBookStatus UserBookStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public string SellerAccountId { get; set; } = string.Empty;
        public Guid? SellerAvatarImageId { get; set; }
        /// <summary>書況照片（依顯示順序）；內容由 GET /api/images/{id} 取得</summary>
        public List<Guid> PhotoIds { get; set; } = new List<Guid>();

        /// <summary>正在排隊的人數</summary>
        public int WaitingCount { get; set; }

        // 目前登入者的狀態；未登入一律 false
        public bool SavedByMe { get; set; }
        public bool InMyCart { get; set; }
        public bool InMyQueue { get; set; }

        // 書的細節
        public UserBookSummaryDto Book { get; set; } = null!;
    }
}