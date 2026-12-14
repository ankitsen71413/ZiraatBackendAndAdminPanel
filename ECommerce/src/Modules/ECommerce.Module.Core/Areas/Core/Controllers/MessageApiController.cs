using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using ECommerce.Infrastructure.Data;
using ECommerce.Module.Core.Events;
using ECommerce.Module.Core.Extensions;
using ECommerce.Module.Core.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Module.Core.Areas.Core.Controllers
{
    [Area("Core")]
    [Route("api/messages")]
    [ApiController]
    public class MessageApiController : ControllerBase
    {
        private readonly IRepository<AdminMessage> _messageRepository;
        private readonly IWorkContext _workContext;
        private readonly IMediator _mediator;

        public MessageApiController(
            IRepository<AdminMessage> messageRepository,
            IWorkContext workContext,
            IMediator mediator)
        {
            _messageRepository = messageRepository;
            _workContext = workContext;
            _mediator = mediator;
        }

        [HttpGet]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Get()
        {
            var messages = await _messageRepository.Query()
                .Where(x => !x.IsDeleted)
                .OrderByDescending(x => x.CreatedOn)
                .Select(x => new
                {
                    id = x.Id,
                    sentTo = x.SentTo,
                    subject = x.Subject,
                    content = x.Content,
                    status = x.Status,
                    createdOn = x.CreatedOn
                })
                .ToListAsync();

            return Ok(messages);
        }

        [HttpGet("my")]
        [Authorize]
        public async Task<IActionResult> GetMyMessages()
        {
            var currentUser = await _workContext.GetCurrentUser();
            if (currentUser?.VendorId == null)
            {
                return Ok(Array.Empty<object>());
            }

            var vendorToken = $",{currentUser.VendorId.Value},";
            var messages = await _messageRepository.Query()
                .Where(x => !x.IsDeleted && x.RecipientVendorIds != null && x.RecipientVendorIds.Contains(vendorToken))
                .OrderByDescending(x => x.CreatedOn)
                .Select(x => new
                {
                    id = x.Id,
                    subject = x.Subject,
                    content = x.Content,
                    status = x.Status,
                    createdOn = x.CreatedOn
                })
                .ToListAsync();

            return Ok(messages);
        }

        [HttpPost("send")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Send([FromBody] SendAdminMessageRequest model)
        {
            if (model == null)
            {
                return BadRequest(new { error = "Invalid message payload." });
            }

            var recipientNames = (model.Recipients ?? new List<MessageRecipientDto>())
                .Select(r => string.IsNullOrWhiteSpace(r?.Name) ? r?.Email ?? r?.PhoneNumber : r.Name.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var recipientVendorIds = (model.Recipients ?? new List<MessageRecipientDto>())
                .Where(r => r?.Id != null && r.Id.Value > 0)
                .Select(r => r.Id.Value)
                .Distinct()
                .ToArray();

            var sentTo = recipientNames.Count > 0
                ? string.Join(", ", recipientNames)
                : (model.SentTo ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(sentTo))
            {
                return BadRequest(new { error = "At least one recipient is required." });
            }

            if (string.IsNullOrWhiteSpace(model.Subject))
            {
                return BadRequest(new { error = "Subject is required." });
            }

            if (string.IsNullOrWhiteSpace(model.Content))
            {
                return BadRequest(new { error = "Content is required." });
            }

            var message = new AdminMessage
            {
                SentTo = sentTo,
                RecipientVendorIds = recipientVendorIds.Length > 0
                    ? $",{string.Join(",", recipientVendorIds)},"
                    : null,
                Subject = model.Subject.Trim(),
                Content = model.Content.Trim(),
                Status = "Sent",
                CreatedOn = DateTimeOffset.Now
            };

            _messageRepository.Add(message);
            await _messageRepository.SaveChangesAsync();

            if (recipientVendorIds.Length > 0)
            {
                await _mediator.Publish(new AdminMessageSent(message, recipientVendorIds));
            }

            return Ok(new
            {
                id = message.Id,
                sentTo = message.SentTo,
                subject = message.Subject,
                content = message.Content,
                status = message.Status,
                createdOn = message.CreatedOn
            });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Delete(long id)
        {
            var message = await _messageRepository.Query().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (message == null)
            {
                return NotFound();
            }

            message.IsDeleted = true;
            await _messageRepository.SaveChangesAsync();
            return NoContent();
        }
    }

    public class SendAdminMessageRequest
    {
        public string SentTo { get; set; }

        public List<MessageRecipientDto> Recipients { get; set; }

        [Required]
        public string Subject { get; set; }

        [Required]
        public string Content { get; set; }
    }

    public class MessageRecipientDto
    {
        public long? Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
    }
}
