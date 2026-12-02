using System;
using System.IO;
using System.Web;
using System.Web.Mvc;

namespace QL_WebBanTraSua.Helpers
{
    public static class ProductImageHelper
    {
        public static string Resolve(HttpContextBase httpContext, string image, string categoryName = null)
        {
            UrlHelper urlHelper = HttpContext.Current != null
                ? new UrlHelper(HttpContext.Current.Request.RequestContext)
                : null;

            if (string.IsNullOrWhiteSpace(image))
            {
                return GetFallback(urlHelper, categoryName);
            }

            string trimmed = image.Trim();
            if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }

            string clean = trimmed.TrimStart('~', '/');

            if (httpContext != null && httpContext.Server != null)
            {
                string contentCandidate = "~/Content/images/" + clean;
                if (File.Exists(httpContext.Server.MapPath(contentCandidate)))
                {
                    return ResolveVirtualPath(urlHelper, contentCandidate);
                }

                string bareName = Path.GetFileName(clean);
                if (!string.IsNullOrEmpty(bareName))
                {
                    string directProdCandidate = "~/Content/images/products/" + bareName;
                    if (File.Exists(httpContext.Server.MapPath(directProdCandidate)))
                    {
                        return ResolveVirtualPath(urlHelper, directProdCandidate);
                    }
                }
            }

            return GetFallback(urlHelper, categoryName);
        }

        private static string ResolveVirtualPath(UrlHelper urlHelper, string virtualPath)
        {
            return urlHelper != null ? urlHelper.Content(virtualPath) : virtualPath.TrimStart('~');
        }

        private static string GetFallback(UrlHelper urlHelper, string categoryName)
        {
            if (!string.IsNullOrEmpty(categoryName))
            {
                if (categoryName.Contains("Cà Phê"))
                    return ResolveVirtualPath(urlHelper, "~/Content/images/web/photo-1517701604599-bb29b565090c.jpg");
                if (categoryName.Contains("Matcha"))
                    return ResolveVirtualPath(urlHelper, "~/Content/images/web/photo-1515823662972-da6a2e4d3002.jpg");
                if (categoryName.Contains("Trái Cây"))
                    return ResolveVirtualPath(urlHelper, "~/Content/images/web/photo-1556679343-c7306c1976bc.jpg");
                if (categoryName.Contains("Đá Xay"))
                    return ResolveVirtualPath(urlHelper, "~/Content/images/web/photo-1572490122747-3968b75cc699.jpg");
            }
            return ResolveVirtualPath(urlHelper, "~/Content/images/web/photo-1541658016709-82535e94bc69.jpg");
        }
    }
}
