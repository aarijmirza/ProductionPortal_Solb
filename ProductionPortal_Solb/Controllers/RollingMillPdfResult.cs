using Rotativa;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Mvc;

namespace ProductionPortal_Solb.Controllers
{
    internal sealed class RollingMillPdfResult : ViewAsPdf
    {
        public RollingMillPdfResult(string viewName, object model = null)
            : base(viewName, model)
        {
        }

        protected override byte[] CallTheDriver(ControllerContext context)
        {
            string jobPath = Path.Combine(Path.GetTempPath(), "rm-report-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(jobPath);
            try
            {
                string htmlPath = Path.Combine(jobPath, "report.html");
                string pdfPath = Path.Combine(jobPath, "report.pdf");
                var view = GetView(context, ViewName, MasterName);
                try
                {
                    var viewData = new ViewDataDictionary(context.Controller.ViewData) { Model = Model };
                    using (var writer = new StreamWriter(htmlPath, false, new UTF8Encoding(false)))
                    {
                        view.View.Render(new ViewContext(context, view.View, viewData, context.Controller.TempData, writer), writer);
                    }
                }
                finally
                {
                    view.ViewEngine.ReleaseView(context, view.View);
                }

                // Use files for both directions so wkhtmltopdf cannot stall on the MVC renderer's pipes.
                var startInfo = new ProcessStartInfo
                {
                    FileName = context.HttpContext.Server.MapPath("~/Rotativa/wkhtmltopdf.exe"),
                    Arguments = GetConvertOptions() + " --encoding utf-8 \"" + htmlPath + "\" \"" + pdfPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using (var process = Process.Start(startInfo))
                {
                    if (!process.WaitForExit(45000))
                    {
                        process.Kill();
                        process.WaitForExit(2000);
                        throw new TimeoutException("The Rolling Mill PDF took too long to generate.");
                    }

                    if (process.ExitCode != 0 || !File.Exists(pdfPath))
                        throw new InvalidOperationException("The Rolling Mill PDF could not be generated.");
                }

                return File.ReadAllBytes(pdfPath);
            }
            finally
            {
                Directory.Delete(jobPath, true);
            }
        }
    }
}
