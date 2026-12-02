using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Model
{
    [Table("ReadingPost")]
    public class ReadingPost
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        [Range(1, 5)]
        public int Rating { get; set; }
        public int Likes { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public int CommentCount { get; set; } = 0;

        public Guid AuthorId { get; set; }  // FK -> AppUser
        public AppUser? AppUser { get; set; }

        // 貼文提到的書（書目，不是某位賣家的上架）；可選
        public Guid? BookId { get; set; }  // FK -> Book
        public Book? Book { get; set; }
    }
}