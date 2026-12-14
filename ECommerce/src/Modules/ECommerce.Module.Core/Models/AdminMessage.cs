using System;
using System.ComponentModel.DataAnnotations;
using ECommerce.Infrastructure.Models;

namespace ECommerce.Module.Core.Models
{
    public class AdminMessage : EntityBase
    {
        public AdminMessage()
        {
            CreatedOn = DateTimeOffset.Now;
            Status = "Sent";
        }

        [Required]
        public string SentTo { get; set; }

        public string RecipientVendorIds { get; set; }

        [Required]
        [StringLength(450)]
        public string Subject { get; set; }

        [Required]
        public string Content { get; set; }

        [StringLength(64)]
        public string Status { get; set; }

        public DateTimeOffset CreatedOn { get; set; }

        public bool IsDeleted { get; set; }
    }
}
