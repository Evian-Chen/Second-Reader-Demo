using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace backend.Dto.ReadingPost
{
    public class CreateReadingPostDto
    {
        [BindNever]
        public Guid Id { get; set; }
        [Required, MinLength(1), MaxLength(200)]
        public string Title { get; set; } = string.Empty;
        [Required, MinLength(1), MaxLength(20000)]
        public string Content { get; set; } = string.Empty;
        [Range(1, 5)]
        public int Rating { get; set; }
        /// <summary>貼文提到的書目 ID（可選；來自 /api/books/catalog）</summary>
        public Guid? BookId { get; set; }
        public DateTime UpdatedAt { get; set; }  // 忽略：時間一律由伺服器決定
    }
}
