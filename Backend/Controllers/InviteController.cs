using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Messaging_App.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Messaging_App.Hubs;
using Messaging_App.Services;

namespace Messaging_App.Controllers;

[Authorize]
[ApiController]
[Route("invites")]
public class InviteController : ModifiedControllerBase
{
    private readonly MessagingAppContext db;
    private readonly IHubContext<ChatHub> hubContext;
    private readonly HubGroupService hubGroupService;
    private readonly PresenceService presenceService;

    public InviteController(MessagingAppContext db, IHubContext<ChatHub> hubContext, HubGroupService hubGroupService, PresenceService presenceService)
    {
        this.db = db;
        this.hubContext = hubContext;
        this.hubGroupService = hubGroupService;
        this.presenceService = presenceService;
    }

    [HttpGet("{code:guid}")]
    public async Task<ActionResult<InvitePreviewResult>> GetInvitePreview(Guid code)
    {
        ServerInvite? foundInvite = await db.ServerInvites.AsNoTracking().FirstOrDefaultAsync(invite => invite.inviteCode == code);

        if(foundInvite == null)
        {
            return NotFound();
        }

        if(foundInvite.maxUses != null && foundInvite.maxUses <= foundInvite.uses)
        {
            return BadRequest("Invite out of uses");
        }

        if(foundInvite.expiresDate != null && foundInvite.expiresDate < DateTimeOffset.UtcNow)
        {
            return BadRequest("Invite has expired");
        }

        //gets the server with its owner and member count
        InvitePreviewResult? result = await db.Servers.AsNoTracking().Where(server => server.id == foundInvite.serverID).Join(db.Users, server => server.ownerID, user => user.id, (server, user) => new InvitePreviewResult{serverID = server.id, serverName = server.serverName, iconUrl = server.iconUrl, ownerUsername = user.username, memberCount = db.ServerMembers.Count(member => member.serverID == server.id)}).FirstOrDefaultAsync();

        if(result == null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    [HttpPost("{code:guid}/join")]
    public async Task<ActionResult<ServerResult>> JoinServer(Guid code)
    {
        long? nullableUserId = GetUserId();
        
        if(nullableUserId == null)
            return Unauthorized();

        long userId = nullableUserId.Value;

        ServerInvite? foundInvite = await db.ServerInvites.FirstOrDefaultAsync(invite => invite.inviteCode == code);

        if(foundInvite == null)
        {
            return NotFound();
        }

        if(foundInvite.maxUses != null && foundInvite.maxUses <= foundInvite.uses)
        {
            return BadRequest("Invite out of uses");
        }

        if(foundInvite.expiresDate != null && foundInvite.expiresDate < DateTimeOffset.Now)
        {
            return BadRequest("Invite has expired");
        }

        ServerMember? foundMember = await db.ServerMembers.AsNoTracking().FirstOrDefaultAsync(member => member.serverID == foundInvite.serverID && member.userID == userId);

        if(foundMember != null)
        {
            return BadRequest("Already a member of this server");
        }

        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync();

        //claims a use in one statement so two users joining at once can't go over maxUses
        int claimed = await db.ServerInvites.Where(invite => invite.inviteCode == code && (invite.maxUses == null || invite.uses < invite.maxUses) && (invite.expiresDate == null || invite.expiresDate > DateTimeOffset.UtcNow)).ExecuteUpdateAsync(setters => setters.SetProperty(invite => invite.uses, invite => invite.uses + 1));

        //another user took the last use after the checks above
        if(claimed == 0)
        {
            return BadRequest("Invite out of uses");
        }

        ServerMember newMember = new ServerMember();
        newMember.serverID = foundInvite.serverID;
        newMember.userID = userId;

        db.ServerMembers.Add(newMember);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        Server? foundServer = await db.Servers.AsNoTracking().FirstOrDefaultAsync(server => server.id == foundInvite.serverID);

        if(foundServer == null)
        {
            return NotFound();
        }

        User? owner = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.id == foundServer.ownerID);

        if(owner == null)
        {
            return NotFound();
        }

        await hubGroupService.AddUserToGroup(userId, $"server_{foundInvite.serverID}");

        User? joiningUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.id == userId);

        //sends the whole member so member lists can show them without refetching
        if(joiningUser != null)
        {
            UserResult joinedMember = new UserResult();
            joinedMember.displayName = joiningUser.displayName;
            joinedMember.username = joiningUser.username;
            joinedMember.profileImageUrl = joiningUser.profileImageUrl;
            joinedMember.activityStatus = presenceService.GetDisplayedStatus(userId, joiningUser.activityStatus);
            joinedMember.accountCreationTime = joiningUser.accountCreationTime;

            await hubContext.Clients.Group($"server_{foundInvite.serverID}").SendAsync("MemberJoined", foundInvite.serverID, joinedMember);
        }

        ServerResult result = new ServerResult();
        result.serverID = foundServer.id;
        result.serverName = foundServer.serverName;
        result.ownerUsername = owner.username;
        result.iconUrl = foundServer.iconUrl;

        //the user's other tabs add the server to their list
        await hubContext.Clients.User(userId.ToString()).SendAsync("ServerJoined", result);

        return Ok(result);
    }
}
