using System.ComponentModel.DataAnnotations;

namespace backend.Dto.Comment
{
    public class UpdateCommentDto
    {
        [Required]
        [MinLength(1)]
        [MaxLength(2000)]
        public string Content { get; set; } = string.Empty;
    }
}
