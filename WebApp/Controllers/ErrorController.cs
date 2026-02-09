using Microsoft.AspNetCore.Mvc;

namespace WebApp.Controllers
{
    public class ErrorController : Controller
    {
        [Route("Error/{statusCode}")]
        public IActionResult HttpStatusCodeHandler(int statusCode)
        {
            ViewBag.StatusCode = statusCode;

            switch (statusCode)
            {
                case 404:
                    ViewBag.ErrorMessage = "Sorry, the page you requested could not be found.";
                    ViewBag.ErrorTitle = "Page Not Found";
                    break;
                case 403:
                    ViewBag.ErrorMessage = "You don't have permission to access this resource.";
                    ViewBag.ErrorTitle = "Access Forbidden";
                    break;
                case 500:
                    ViewBag.ErrorMessage = "An internal server error occurred. Please try again later.";
                    ViewBag.ErrorTitle = "Server Error";
                    break;
                default:
                    ViewBag.ErrorMessage = "An error occurred while processing your request.";
                    ViewBag.ErrorTitle = "Error";
                    break;
            }

            return View("Error");
        }

        [Route("Error")]
        public IActionResult Error()
        {
            return View();
        }
    }
}
