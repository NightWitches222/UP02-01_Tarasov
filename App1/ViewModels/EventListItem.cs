using System;

namespace App1
{
    public class EventListItem
    {
        public int EventId { get; set; }
        public int? DirectionId { get; set; }
        public string Name { get; set; }
        public string DirectionName { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string CityName { get; set; }
        public string OrganizerName { get; set; }
        public string LogoPath { get; set; }
        public string Description { get; set; }
        public bool IsRegistered { get; set; }
        public bool IsParticipantView { get; set; }

        public string DateRange
        {
            get { return string.Format("{0:dd.MM.yyyy} - {1:dd.MM.yyyy}", StartDate, EndDate); }
        }
    }
}
