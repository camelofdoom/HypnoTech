namespace HypnoTech.Cms.FlashMessages
{
    public interface IFlashMessage
    {
        void Confirmation(string message);
        void Confirmation(string title, string message);
        void Danger(string message);
        void Danger(string title, string message);
    }
}
