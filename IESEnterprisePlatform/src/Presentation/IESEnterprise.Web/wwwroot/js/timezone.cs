namespace IESEnterprise.Web.wwwroot.js
{
    public class timezone
    {
        window.getTimezoneOffsetMinutes = () => new Date().getTimezoneOffset();
    }
}
