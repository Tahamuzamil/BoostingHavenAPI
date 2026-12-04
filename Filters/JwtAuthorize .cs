using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace BoostingHaven.Filters
{
    public class JwtAuthorize : Attribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;

            // 1. Ensure the JWT token was valid and user is authenticated
            if (user?.Identity == null || !user.Identity.IsAuthenticated)
            {
                context.Result = new UnauthorizedResult();
                return;
            }

            // 2. Extract a custom claim (e.g., "customer_id" or "ochre_id")
            var customerIdClaim = user.FindFirst("customer_id")?.Value
                                  ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(customerIdClaim))
            {
                // Token is valid, but lacks the required customer claim
                context.Result = new ForbidResult();
                return;
            }

            // 3. Store the extracted value in HttpContext.Items for controller access
            context.HttpContext.Items["CustomerId"] = customerIdClaim;
        }
    }


}
