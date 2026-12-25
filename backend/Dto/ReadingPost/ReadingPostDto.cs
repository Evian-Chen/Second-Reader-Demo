using System;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace backend.Dto.ReadingPost
{
    /// <summary>貼文提到的書目（Book 表，非某位賣家的上架）</summary>
    public class PostBookDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string ISBN { get; set; } = string.Empty;
        /// <summary>這本書目前上架中的數量（0 = 沒有人在賣）</summary>
        public int ListedCount { get; set; }
    }

    public class ReadingPostDto
    {
        [BindNever]
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public int Rating { get; set; }
        public int Likes { get; set; }
        public int CommentCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string AccountId { get; set; } = string.Empty;
        /// <summary>作者的頭像</summary>
        public Guid? AvatarImageId { get; set; }
        /// <summary>目前登入者是否已按讚（未登入為 false）</summary>
        public bool LikedByMe { get; set; }
        /// <summary>目前登入者是否已收藏（未登入為 false）</summary>
        public bool SavedByMe { get; set; }
        public Guid? BookId { get; set; }
        public PostBookDto? Book { get; set; }
    }
}
