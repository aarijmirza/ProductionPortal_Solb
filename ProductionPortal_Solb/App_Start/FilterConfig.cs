using ProductionPortal_Solb.App_Start;
using System.Web;
using System.Web.Mvc;

namespace ProductionPortal_Solb
{
    public class FilterConfig
    {
        public static void RegisterGlobalFilters(GlobalFilterCollection filters)
        {
            filters.Add(new ProductionPortal_Solb.Controllers.PortalFormAccess(), -1);
            filters.Add(new HandleErrorAttribute());
            filters.Add(new NoCacheAttribute());
        }
    }
}
