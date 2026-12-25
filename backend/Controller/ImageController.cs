using backend.Dto.Error;
using backend.Exceptions;
using backend.Interface;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controller
{
    [Route("api/images")]
    [ApiController]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    public class ImageController(IImageRepository images) : ControllerBase
    {
        /// <summary>
        /// 取得圖片內容（書況照片或頭像，公開）。同一個 Id 的內容不會改變，所以可以長期快取
        /// </summary>
        [HttpGet("{id:guid}")]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> Get([FromRoute] Guid id)
        {
            var image = await images.GetAsync(id) ?? throw new NotFoundException(ErrorCodes.ImageNotFound, "Image not found.");
            Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            // Vercel 的 CDN：同一張圖不必每次都喚醒後端與資料庫；只存 7 天，刪掉的圖才會消失
            Response.Headers["CDN-Cache-Control"] = "public, max-age=604800";
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(image.Data, image.ContentType);
        }
    }
}
