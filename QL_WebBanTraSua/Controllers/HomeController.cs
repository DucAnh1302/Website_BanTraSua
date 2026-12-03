using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace QL_WebBanTraSua.Controllers
{
    public class HomeController : Controller
    {
        // Hiển thị trang chủ mặc định
        public ActionResult Index()
        {
            return View();
        }

        // Hiển thị trang giới thiệu ứng dụng
        public ActionResult About()
        {
            ViewBag.Message = "Your application description page.";

            return View();
        }

        // Hiển thị trang thông tin liên hệ
        public ActionResult Contact()
        {
            ViewBag.Message = "Your contact page.";

            return View();
        }
    }
}
