using System;
using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace backend.Dto.Book
{
    public class OcrIsbnForm
    {
        [Required]
        public IFormFile Img { get; set; } = default!;
    }
}