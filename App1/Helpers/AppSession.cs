namespace App1
{
    public static class AppSession
    {
        public static Account CurrentAccount { get; set; }
        public static Person CurrentPerson { get; set; }
        public static bool IsGuest { get; set; }

        public static void Clear()
        {
            CurrentAccount = null;
            CurrentPerson = null;
            IsGuest = false;
        }
    }
}
