using System;
using backend.Enums;

namespace backend.Dto.GoogleBook
{
    /// <summary>書目（Book 表）</summary>
    public class CatalogBookDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string ISBN { get; set; } = string.Empty;
        public BookCategory BookCategory { get; set; }
    }

    public class AddCatalogBookDto
    {
        [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(20, MinimumLength = 10)]
        public string ISBN { get; set; } = string.Empty;
    }
}
