namespace backend.Dto
{
    public class ImageUploadForm
    {
        /// <summary>JPEG / PNG / WebP，上限 500 KB</summary>
        public IFormFile? Image { get; set; }
    }
}
