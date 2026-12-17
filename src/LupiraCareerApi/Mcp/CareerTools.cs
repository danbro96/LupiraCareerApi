using System.ComponentModel;
using Lupira.Identity.Marten.AspNetCore;
using Lupira.Mcp;
using Lupira.Results;
using LupiraCareerApi.Core.Application;
using LupiraCareerApi.Core.Domain.Artifacts;
using LupiraCareerApi.Core.Domain.Media;
using LupiraCareerApi.Core.Domain.Shared;
using LupiraCareerApi.Core.Domain.Skills;
using LupiraCareerApi.Core.Dtos;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace LupiraCareerApi.Mcp;

/// <summary>
/// The agent's MCP tool surface, mounted at /mcp. Each tool resolves the caller via <see cref="CurrentUser"/>
/// and delegates to the same Core services as REST, so everything is scoped to the caller's own career graph.
/// Non-Ok outcomes surface as a structured <see cref="McpException"/> tool error.
/// </summary>
[McpServerToolType]
public sealed class CareerTools
{
    [McpServerTool(Name = "list_engagements", UseStructuredContent = true)]
    [Description("List every engagement on the caller's career graph — the spans of Employment, Study, Hobby, " +
        "Volunteer or OpenSource work, each hanging off one organization. Returns the whole set with no filter, " +
        "so use it to orient before drilling in; each entry carries its start/end dates (a null End means " +
        "ongoing), its title history, and the ids of the skills exercised there. It does not return the projects " +
        "filed under an engagement — call list_projects with that engagement id for those.")]
    public static async Task<IReadOnlyList<EngagementDto>> ListEngagements(EngagementService engagements, CurrentUser user) =>
        (await engagements.ListAsync((await user.GetAsync()).Id)).Require();

    [McpServerTool(Name = "create_engagement", UseStructuredContent = true)]
    [Description("Record a new engagement — one span of Employment, Study, Hobby, Volunteer or OpenSource work — " +
        "under an organization the caller already has. The organization must exist first, so call " +
        "list_organizations to find its id or create_organization to add it. Leave the end date unset for " +
        "something still ongoing. Use this for the engagement itself, not for the work done inside it: individual " +
        "pieces of work are projects (create_project).")]
    public static async Task<EngagementDto> CreateEngagement(EngagementService engagements, CurrentUser user, CreateEngagementRequest request) =>
        (await engagements.CreateAsync((await user.GetAsync()).Id, request)).Require();

    [McpServerTool(Name = "update_engagement", UseStructuredContent = true)]
    [Description("Revise an engagement's summary, kind or location, correct its start date, or end it by giving " +
        "an end date and optional reason. Only the fields given change. Titles and skill links are not edited " +
        "here: use assume_title, update_title and attach_engagement_skill for those.")]
    public static async Task<EngagementDto> UpdateEngagement(
        EngagementService engagements, CurrentUser user,
        [Description("The engagement id.")] Guid engagementId,
        UpdateEngagementRequest request) =>
        (await engagements.UpdateAsync((await user.GetAsync()).Id, engagementId, request)).Require();

    [McpServerTool(Name = "assume_title", UseStructuredContent = true)]
    [Description("Record the caller taking on a title within an engagement from a date — the first title, or a " +
        "promotion or role change. Any title still open is closed on that date, so call it once per title in " +
        "chronological order to build the title history.")]
    public static async Task<EngagementDto> AssumeTitle(
        EngagementService engagements, CurrentUser user,
        [Description("The engagement id.")] Guid engagementId,
        AssumeTitleRequest request) =>
        (await engagements.AssumeTitleAsync((await user.GetAsync()).Id, engagementId, request)).Require();

    [McpServerTool(Name = "update_title", UseStructuredContent = true)]
    [Description("Correct a title's wording or start date, or close it on a date without a successor. Moving a start " +
        "does not adjust the previous title's end. The title id comes from the engagement's title history " +
        "(list_engagements). Use assume_title instead for a new role.")]
    public static async Task<EngagementDto> UpdateTitle(
        EngagementService engagements, CurrentUser user,
        [Description("The engagement id.")] Guid engagementId,
        [Description("The title id within that engagement.")] Guid titleId,
        UpdateTitleRequest request) =>
        (await engagements.UpdateTitleAsync((await user.GetAsync()).Id, engagementId, titleId, request)).Require();

    [McpServerTool(Name = "attach_engagement_skill", UseStructuredContent = true)]
    [Description("Link a skill to an engagement as one it exercised, or revise an existing link. Intensity says " +
        "how central the skill was there (Touched, Regular or Core). A link does not change the skill's maturity: " +
        "learn_skill and deepen_skill do that.")]
    public static async Task<EngagementDto> AttachEngagementSkill(
        EngagementService engagements, CurrentUser user,
        [Description("The engagement id.")] Guid engagementId,
        [Description("The skill id.")] Guid skillId,
        [Description("How central the skill was to the engagement.")] Intensity intensity,
        [Description("When the skill first came into play there.")] DateOnly? on = null) =>
        (await engagements.AttachSkillAsync((await user.GetAsync()).Id, engagementId, skillId,
            new EngagementSkillLinkRequest { Intensity = intensity, On = on })).Require();

    [McpServerTool(Name = "detach_engagement_skill", UseStructuredContent = true)]
    [Description("Remove a skill link from an engagement.")]
    public static async Task<EngagementDto> DetachEngagementSkill(
        EngagementService engagements, CurrentUser user,
        [Description("The engagement id.")] Guid engagementId,
        [Description("The skill id.")] Guid skillId) =>
        (await engagements.DetachSkillAsync((await user.GetAsync()).Id, engagementId, skillId)).Require();

    [McpServerTool(Name = "discard_engagement", UseStructuredContent = true)]
    [Description("Remove an engagement created by mistake from every read, public or private. Refused while " +
        "projects are filed under it: move them with set_project_engagement first. To record that an engagement " +
        "finished, use update_engagement with an end date instead.")]
    public static async Task<string> DiscardEngagement(
        EngagementService engagements, CurrentUser user,
        [Description("The engagement id.")] Guid engagementId)
    {
        (await engagements.DiscardAsync((await user.GetAsync()).Id, engagementId)).Require();
        return "Discarded.";
    }

    [McpServerTool(Name = "list_projects", UseStructuredContent = true)]
    [Description("List the caller's projects — discrete pieces of work, each Professional, Personal, OpenSource " +
        "or Academic, and each Active, Shipped, Shelved or Archived. Pass an engagement id to see only the work " +
        "done during that job or course; omit it for every project including standalone ones that belong to no " +
        "engagement. Each entry carries its status, dates, outcome, optional URL and the ids of the skills it " +
        "exercised.")]
    public static async Task<IReadOnlyList<ProjectDto>> ListProjects(
        ProjectService projects, CurrentUser user,
        [Description("Restrict to projects under this engagement id.")] Guid? engagementId = null) =>
        (await projects.ListAsync((await user.GetAsync()).Id, engagementId)).Require();

    [McpServerTool(Name = "create_project", UseStructuredContent = true)]
    [Description("Record a discrete piece of work as a project — Professional, Personal, OpenSource or Academic. " +
        "File it under an engagement when it was done as part of a job or course; leave the engagement unset for " +
        "standalone work such as a side project. Status tracks its life (Active while in flight, then Shipped, " +
        "Shelved or Archived), and the outcome field is the place for what it actually achieved. The narrative is " +
        "the long-form Markdown case study (problem, approach, outcome) shown on the project's public page.")]
    public static async Task<ProjectDto> CreateProject(ProjectService projects, CurrentUser user, CreateProjectRequest request) =>
        (await projects.CreateAsync((await user.GetAsync()).Id, request)).Require();

    [McpServerTool(Name = "update_project", UseStructuredContent = true)]
    [Description("Change a project's title, kind, start date, short description, URL, Markdown narrative, " +
        "estimated hours, plus the caller's role (Solo, Lead or Contributor), team size (people including the caller; " +
        "0 clears it), audience (Internal, Customers, Public or Personal) and impact figures (label and value pairs " +
        "such as Revenue / 1.89 MSEK that replace the current list; an empty list clears them). Only the fields " +
        "given change; an empty narrative clears it and 0 hours clears the hours. Use this to write or revise the long-form case " +
        "study after the project exists. Lifecycle moves (ship, shelve, archive) and engagement or skill links are " +
        "not edited here.")]
    public static async Task<ProjectDto> UpdateProject(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        UpdateProjectRequest request) =>
        (await projects.UpdateAsync((await user.GetAsync()).Id, projectId, request)).Require();

    [McpServerTool(Name = "ship_project", UseStructuredContent = true)]
    [Description("Mark a project Shipped on a date, with an outcome stating what it achieved — measurable where " +
        "possible. The ship date becomes the project's end date.")]
    public static async Task<ProjectDto> ShipProject(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        ShipProjectRequest request) =>
        (await projects.ShipAsync((await user.GetAsync()).Id, projectId, request)).Require();

    [McpServerTool(Name = "shelve_project", UseStructuredContent = true)]
    [Description("Mark a project Shelved on a date: stopped before shipping. The date becomes the project's end " +
        "date and the reason is kept as its outcome.")]
    public static async Task<ProjectDto> ShelveProject(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        ShelveProjectRequest request) =>
        (await projects.ShelveAsync((await user.GetAsync()).Id, projectId, request)).Require();

    [McpServerTool(Name = "archive_project", UseStructuredContent = true)]
    [Description("Mark a project Archived: kept on record but no longer featured.")]
    public static async Task<ProjectDto> ArchiveProject(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId) =>
        (await projects.ArchiveAsync((await user.GetAsync()).Id, projectId)).Require();

    [McpServerTool(Name = "reopen_project", UseStructuredContent = true)]
    [Description("Return a Shipped, Shelved or Archived project to Active: work on it continues. Its end date " +
        "and outcome are cleared.")]
    public static async Task<ProjectDto> ReopenProject(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId) =>
        (await projects.ReopenAsync((await user.GetAsync()).Id, projectId)).Require();

    [McpServerTool(Name = "set_project_engagement", UseStructuredContent = true)]
    [Description("File a project under one of the caller's engagements, or pass no engagement id to make it " +
        "standalone.")]
    public static async Task<ProjectDto> SetProjectEngagement(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        [Description("The engagement to file it under; omit or null to detach.")] Guid? engagementId = null)
    {
        var ownerId = (await user.GetAsync()).Id;
        var result = engagementId is Guid id
            ? await projects.AttachToEngagementAsync(ownerId, projectId, id)
            : await projects.DetachFromEngagementAsync(ownerId, projectId);
        return result.Require();
    }

    [McpServerTool(Name = "attach_project_skill", UseStructuredContent = true)]
    [Description("Link a skill to a project as one it exercised, or revise an existing link: the link is replaced " +
        "by what is given. Intensity says how central the skill was to the project (Touched, Regular or Core); " +
        "hours is an optional estimate of the time spent with the skill there and can't exceed the project's own " +
        "hours. A link does not change the skill's maturity: learn_skill and deepen_skill do that.")]
    public static async Task<ProjectDto> AttachProjectSkill(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        [Description("The skill id.")] Guid skillId,
        [Description("How central the skill was to the project.")] Intensity intensity,
        [Description("Estimated hours spent with the skill on the project; omit when unknown.")] int? hours = null,
        [Description("When the skill first came into play there.")] DateOnly? on = null) =>
        (await projects.AttachSkillAsync((await user.GetAsync()).Id, projectId, skillId,
            new ProjectSkillLinkRequest { Intensity = intensity, Hours = hours, On = on })).Require();

    [McpServerTool(Name = "set_project_skills", UseStructuredContent = true)]
    [Description("Replace a project's whole skill list in one step: skills given are linked or revised, skills left " +
        "out are removed. Link the most specific skill (Autodesk Inventor, not CAD): a parent skill's use is added up " +
        "from its children. Intensity is Touched, Regular or Core; hours are estimates and can't exceed the project's " +
        "hours, so set the project's hours with update_project first. Pass dryRun to see the result and warnings " +
        "without saving. Warnings: ParentAndChildLinked (a parent is linked next to its own child or grandchild), " +
        "CoreUnderThirdOfProjectHours, HoursMissing (a Core or Regular link without hours). A link does not change " +
        "the skill's maturity.")]
    public static async Task<ProjectSkillsResultDto> SetProjectSkills(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        SetProjectSkillsRequest request) =>
        (await projects.SetSkillsAsync((await user.GetAsync()).Id, projectId, request)).Require();

    [McpServerTool(Name = "detach_project_skill", UseStructuredContent = true)]
    [Description("Remove a skill link from a project.")]
    public static async Task<ProjectDto> DetachProjectSkill(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        [Description("The skill id.")] Guid skillId) =>
        (await projects.DetachSkillAsync((await user.GetAsync()).Id, projectId, skillId)).Require();

    [McpServerTool(Name = "record_project_milestone", UseStructuredContent = true)]
    [Description("Record a dated moment in a project: a first prototype, a launch, a decision. It can't be dated " +
        "before the project's start. media, when given, must be one of the caller's media already linked to the " +
        "project. Milestones come back in date order on the project.")]
    public static async Task<ProjectDto> RecordProjectMilestone(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        [Description("The day it happened.")] DateOnly on,
        [Description("A short title.")] string title,
        [Description("A sentence of context; omit when the title says it all.")] string? note = null,
        [Description("A media id linked to the project, shown with the milestone.")] Guid? mediaId = null) =>
        (await projects.RecordMilestoneAsync((await user.GetAsync()).Id, projectId,
            new ProjectMilestoneRequest { On = on, Title = title, Note = note, MediaId = mediaId })).Require();

    [McpServerTool(Name = "revise_project_milestone", UseStructuredContent = true)]
    [Description("Replace a milestone's date, title, note and media with what is given.")]
    public static async Task<ProjectDto> ReviseProjectMilestone(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        [Description("The milestone id, from the project's milestones.")] Guid milestoneId,
        [Description("The day it happened.")] DateOnly on,
        [Description("A short title.")] string title,
        [Description("A sentence of context; omit to clear.")] string? note = null,
        [Description("A media id linked to the project; omit to clear.")] Guid? mediaId = null) =>
        (await projects.ReviseMilestoneAsync((await user.GetAsync()).Id, projectId, milestoneId,
            new ProjectMilestoneRequest { On = on, Title = title, Note = note, MediaId = mediaId })).Require();

    [McpServerTool(Name = "remove_project_milestone", UseStructuredContent = true)]
    [Description("Remove a milestone from a project.")]
    public static async Task<ProjectDto> RemoveProjectMilestone(
        ProjectService projects, CurrentUser user,
        [Description("The project id.")] Guid projectId,
        [Description("The milestone id.")] Guid milestoneId) =>
        (await projects.RemoveMilestoneAsync((await user.GetAsync()).Id, projectId, milestoneId)).Require();

    [McpServerTool(Name = "list_skills", UseStructuredContent = true)]
    [Description("List every skill on the caller's graph with the maturity it has reached — Aware, Working, " +
        "Fluent, Expert or Teaching. Skills are categorised (Language, Framework, Tool, Platform, Method, Domain, " +
        "Other, SpokenLanguage), may nest under a parent skill, and carry aliases so the same thing found under another name " +
        "resolves to one entry. Retired skills are included and flagged, so filter on that when you only want the " +
        "live set. Maturity here is the current standing only — it does not return the history of how it got " +
        "there.")]
    public static async Task<IReadOnlyList<SkillDto>> ListSkills(SkillService skills, CurrentUser user) =>
        (await skills.ListAsync((await user.GetAsync()).Id)).Require();

    [McpServerTool(Name = "create_skill", UseStructuredContent = true)]
    [Description("Add a skill to the caller's graph, categorised as a Language, Framework, Tool, Platform, " +
        "Method, Domain, Other or SpokenLanguage (Swedish, English: a language one speaks, as opposed to a " +
        "programming Language). Give aliases for the other names the same skill goes by so later mentions " +
        "resolve to this one entry, and set a parent skill to nest a specific under a general one (a framework " +
        "under its language, say). Check list_skills first — a skill the caller already has, possibly under an " +
        "alias, should not be created twice. This only registers the skill: learn_skill and deepen_skill set its " +
        "maturity; attach_project_skill and attach_engagement_skill record where it was used. New skills are " +
        "private until set_published.")]
    public static async Task<SkillDto> CreateSkill(SkillService skills, CurrentUser user, RegisterSkillRequest request) =>
        (await skills.RegisterAsync((await user.GetAsync()).Id, request)).Require();

    [McpServerTool(Name = "learn_skill", UseStructuredContent = true)]
    [Description("Record when the caller first learned a skill and at what maturity, in some context (an " +
        "engagement, project or external label such as a school or course). This sets the skill's first-learned " +
        "date; call it once per skill, then use deepen_skill for later maturity steps.")]
    public static async Task<SkillDto> LearnSkill(
        SkillService skills, CurrentUser user,
        [Description("The skill id.")] Guid skillId,
        LearnSkillRequest request) =>
        (await skills.LearnAsync((await user.GetAsync()).Id, skillId, request)).Require();

    [McpServerTool(Name = "revise_skill_learning", UseStructuredContent = true)]
    [Description("Correct when the caller first learned a skill, at what maturity and in what context, replacing " +
        "what learn_skill recorded. Only possible while the skill has no deepening; retract_skill_deepening withdraws them.")]
    public static async Task<SkillDto> ReviseSkillLearning(
        SkillService skills, CurrentUser user,
        [Description("The skill id.")] Guid skillId,
        LearnSkillRequest request) =>
        (await skills.ReviseLearningAsync((await user.GetAsync()).Id, skillId, request)).Require();

    [McpServerTool(Name = "deepen_skill", UseStructuredContent = true)]
    [Description("Record a step in a skill's maturity — from one level to the next — on a date and in a context, " +
        "with an optional note on what drove it. This appends to the skill's history; the latest step is its " +
        "current maturity.")]
    public static async Task<SkillDto> DeepenSkill(
        SkillService skills, CurrentUser user,
        [Description("The skill id.")] Guid skillId,
        DeepenSkillRequest request) =>
        (await skills.DeepenAsync((await user.GetAsync()).Id, skillId, request)).Require();

    [McpServerTool(Name = "retract_skill_deepening", UseStructuredContent = true)]
    [Description("Withdraw the latest step deepen_skill recorded, returning the skill to the maturity that step " +
        "started from. Use it to correct a mis-recorded step: retract, then deepen again. Retracting every step " +
        "lets revise_skill_learning correct the learning.")]
    public static async Task<SkillDto> RetractSkillDeepening(
        SkillService skills, CurrentUser user,
        [Description("The skill id.")] Guid skillId) =>
        (await skills.RetractLatestDeepeningAsync((await user.GetAsync()).Id, skillId)).Require();

    [McpServerTool(Name = "update_skill", UseStructuredContent = true)]
    [Description("Rename a skill, change its category, or nest it under a parent skill. Only the fields given " +
        "change. Aliases are added with add_skill_alias.")]
    public static async Task<SkillDto> UpdateSkill(
        SkillService skills, CurrentUser user,
        [Description("The skill id.")] Guid skillId,
        UpdateSkillRequest request) =>
        (await skills.UpdateAsync((await user.GetAsync()).Id, skillId, request)).Require();

    [McpServerTool(Name = "add_skill_alias", UseStructuredContent = true)]
    [Description("Add another name the same skill goes by, so later mentions under that name resolve to it.")]
    public static async Task<SkillDto> AddSkillAlias(
        SkillService skills, CurrentUser user,
        [Description("The skill id.")] Guid skillId,
        [Description("The other name.")] string alias) =>
        (await skills.AddAliasAsync((await user.GetAsync()).Id, skillId, alias)).Require();

    [McpServerTool(Name = "retire_skill", UseStructuredContent = true)]
    [Description("Mark a skill retired: no longer practised, kept with its history.")]
    public static async Task<SkillDto> RetireSkill(
        SkillService skills, CurrentUser user,
        [Description("The skill id.")] Guid skillId) =>
        (await skills.RetireAsync((await user.GetAsync()).Id, skillId)).Require();

    [McpServerTool(Name = "list_organizations", UseStructuredContent = true)]
    [Description("List the organizations on the caller's graph — the Companies, Schools, Nonprofits and Others " +
        "that engagements hang off. Returns the whole set unfiltered; call it to find the id you need before " +
        "creating an engagement. Each entry carries its kind and optional URL. It does not return the engagements " +
        "at each organization — use list_engagements for those.")]
    public static async Task<IReadOnlyList<OrganizationDto>> ListOrganizations(OrganizationService orgs, CurrentUser user) =>
        (await orgs.ListAsync((await user.GetAsync()).Id)).Require();

    [McpServerTool(Name = "create_organization", UseStructuredContent = true)]
    [Description("Add an organization — a Company, School, Nonprofit or Other — so engagements can hang off it. " +
        "This is the first step when recording a job or course at a place the caller has not logged before; " +
        "check list_organizations first to avoid a duplicate. Creating one records only the organization, not any " +
        "engagement there: follow with create_engagement for the actual span of work or study.")]
    public static async Task<OrganizationDto> CreateOrganization(OrganizationService orgs, CurrentUser user, CreateOrganizationRequest request) =>
        (await orgs.CreateAsync((await user.GetAsync()).Id, request)).Require();

    [McpServerTool(Name = "update_organization", UseStructuredContent = true)]
    [Description("Rename an organization or change its kind or URL. Only the fields given change.")]
    public static async Task<OrganizationDto> UpdateOrganization(
        OrganizationService orgs, CurrentUser user,
        [Description("The organization id.")] Guid organizationId,
        UpdateOrganizationRequest request) =>
        (await orgs.UpdateAsync((await user.GetAsync()).Id, organizationId, request)).Require();

    [McpServerTool(Name = "update_profile", UseStructuredContent = true)]
    [Description("Change the caller's profile header — name, tagline, bio, location, contact email and phone, and links. Only the fields " +
        "given change; an empty value clears one. Publication and the public handle are not changed here.")]
    public static async Task<ProfileDto> UpdateProfile(ProfileService profiles, CurrentUser user, ReviseProfileRequest request) =>
        (await profiles.ReviseAsync((await user.GetAsync()).Id, request)).Require();

    [McpServerTool(Name = "list_artifacts", UseStructuredContent = true)]
    [Description("List the caller's artifacts — repos, pull requests, posts, talks, videos, certifications and " +
        "papers — with the projects, engagements and skills each is linked to.")]
    public static async Task<IReadOnlyList<ArtifactDto>> ListArtifacts(ArtifactService artifacts, CurrentUser user) =>
        (await artifacts.ListAsync((await user.GetAsync()).Id)).Require();

    [McpServerTool(Name = "register_artifact", UseStructuredContent = true)]
    [Description("Register an artifact: a URL to something produced, such as a repo, post, talk or certification. " +
        "Check list_artifacts first to avoid a duplicate, then link it with link_artifact.")]
    public static async Task<ArtifactDto> RegisterArtifact(ArtifactService artifacts, CurrentUser user, RegisterArtifactRequest request) =>
        (await artifacts.RegisterAsync((await user.GetAsync()).Id, request)).Require();

    [McpServerTool(Name = "link_artifact", UseStructuredContent = true)]
    [Description("Link an artifact to a project, engagement or skill. A skill link needs a role: Evidence (proves " +
        "the skill), Output (made with it) or Source (learned from it).")]
    public static async Task<ArtifactDto> LinkArtifact(
        ArtifactService artifacts, CurrentUser user,
        [Description("The artifact id.")] Guid artifactId,
        [Description("What the target id names.")] ArtifactTargetKind targetKind,
        [Description("The project, engagement or skill id.")] Guid targetId,
        [Description("Required for a skill link; ignored otherwise.")] ArtifactRole? role = null)
    {
        var ownerId = (await user.GetAsync()).Id;
        var result = targetKind switch
        {
            ArtifactTargetKind.Project => await artifacts.LinkToProjectAsync(ownerId, artifactId, targetId),
            ArtifactTargetKind.Engagement => await artifacts.LinkToEngagementAsync(ownerId, artifactId, targetId),
            ArtifactTargetKind.Skill when role is ArtifactRole r => await artifacts.LinkToSkillAsync(ownerId, artifactId, targetId, r),
            ArtifactTargetKind.Skill => OpResult<ArtifactDto>.Invalid("A role is required to link an artifact to a skill."),
            _ => throw new McpException($"Unknown target kind {targetKind}."),
        };
        return result.Require();
    }

    [McpServerTool(Name = "unlink_artifact", UseStructuredContent = true)]
    [Description("Remove an artifact's link to a project, engagement or skill. The artifact itself is kept.")]
    public static async Task<ArtifactDto> UnlinkArtifact(
        ArtifactService artifacts, CurrentUser user,
        [Description("The artifact id.")] Guid artifactId,
        [Description("What the target id names.")] ArtifactTargetKind targetKind,
        [Description("The project, engagement or skill id.")] Guid targetId) =>
        (await artifacts.UnlinkAsync((await user.GetAsync()).Id, artifactId, targetKind, targetId)).Require();

    [McpServerTool(Name = "get_resume", UseStructuredContent = true)]
    [Description("Get the caller's résumé composed in one call: the profile header plus their engagements, " +
        "projects and skills, already assembled with organization names resolved. Use this instead of calling " +
        "list_engagements, list_projects and list_skills separately whenever the goal is a whole CV or a summary " +
        "of the career. Scope is everything the caller owns, so it is a superset view rather than a filtered one; " +
        "reach for the individual list tools when you want one slice or need to filter projects by engagement.")]
    public static async Task<ResumeDto> GetResume(ResumeService resume, CurrentUser user) =>
        (await resume.GetResumeAsync((await user.GetAsync()).Id)).Require();

    [McpServerTool(Name = "set_published", UseStructuredContent = true)]
    [Description("Show or hide an engagement, project, skill, media asset or artifact on the caller's public portfolio. " +
        "Everything starts private. A published project still stays hidden while its engagement is private, and " +
        "links or skill-timeline entries pointing at a private item are left out publicly.")]
    public static async Task<PublicationDto> SetPublished(
        EngagementService engagements, ProjectService projects, SkillService skills, MediaService media, ArtifactService artifacts, CurrentUser user,
        [Description("What kind of item the id names.")] PortfolioItemKind kind,
        [Description("The item id.")] Guid id,
        [Description("True to publish, false to make private.")] bool published)
    {
        var ownerId = (await user.GetAsync()).Id;
        var isPublished = kind switch
        {
            PortfolioItemKind.Engagement => (await engagements.SetPublishedAsync(ownerId, id, published)).Require().IsPublished,
            PortfolioItemKind.Project => (await projects.SetPublishedAsync(ownerId, id, published)).Require().IsPublished,
            PortfolioItemKind.Media => (await media.SetPublishedAsync(ownerId, id, published)).Require().IsPublished,
            PortfolioItemKind.Artifact => (await artifacts.SetPublishedAsync(ownerId, id, published)).Require().IsPublished,
            PortfolioItemKind.Skill => (await skills.SetPublishedAsync(ownerId, id, published)).Require().IsPublished,
            _ => throw new McpException($"Unknown kind {kind}."),
        };
        return new PublicationDto { Kind = kind, Id = id, IsPublished = isPublished };
    }

    [McpServerTool(Name = "set_prominence", UseStructuredContent = true)]
    [Description("Set how prominently an engagement, project or skill shows on the caller's public portfolio. " +
        "Standard is the default. Featured items are shown first. Unlisted items stay public but are left out of " +
        "listings; an Unlisted engagement is still named on its projects. Independent of set_published.")]
    public static async Task<ProminenceDto> SetProminence(
        EngagementService engagements, ProjectService projects, SkillService skills, CurrentUser user,
        [Description("What kind of item the id names: Engagement, Project or Skill.")] PortfolioItemKind kind,
        [Description("The item id.")] Guid id,
        [Description("The new prominence.")] Prominence prominence)
    {
        var ownerId = (await user.GetAsync()).Id;
        var set = kind switch
        {
            PortfolioItemKind.Engagement => (await engagements.SetProminenceAsync(ownerId, id, prominence)).Require().Prominence,
            PortfolioItemKind.Project => (await projects.SetProminenceAsync(ownerId, id, prominence)).Require().Prominence,
            PortfolioItemKind.Skill => (await skills.SetProminenceAsync(ownerId, id, prominence)).Require().Prominence,
            _ => OpResult<Prominence>.Invalid("Prominence applies to engagements, projects and skills only.").Require(),
        };
        return new ProminenceDto { Kind = kind, Id = id, Prominence = set };
    }

    [McpServerTool(Name = "list_media", UseStructuredContent = true)]
    [Description("List the caller's media assets — images and clips illustrating projects and skills — each with a " +
        "presigned read URL and the projects and skills it is linked to.")]
    public static async Task<IReadOnlyList<MediaDto>> ListMedia(MediaService media, CurrentUser user) =>
        (await media.ListAsync((await user.GetAsync()).Id)).Require();

    [McpServerTool(Name = "request_media_upload", UseStructuredContent = true)]
    [Description("Start a media upload: returns a blobRef and a presigned uploadUrl valid for an hour. PUT the file " +
        "bytes to uploadUrl with the same Content-Type header, then call register_media with the blobRef.")]
    public static async Task<MediaUploadDto> RequestMediaUpload(
        MediaService media, CurrentUser user,
        [Description("The file's MIME type, e.g. image/jpeg.")] string contentType,
        [Description("Original file name; only its extension is kept.")] string? fileName = null) =>
        (await media.RequestUploadAsync((await user.GetAsync()).Id, new MediaUploadRequest { ContentType = contentType, FileName = fileName })).Require();

    [McpServerTool(Name = "register_media", UseStructuredContent = true)]
    [Description("Register an uploaded file as a media asset, with alt text and an optional caption. The blobRef " +
        "must come from request_media_upload. It starts private; link it with link_media and publish it with " +
        "set_published.")]
    public static async Task<MediaDto> RegisterMedia(MediaService media, CurrentUser user, RegisterMediaRequest request) =>
        (await media.RegisterAsync((await user.GetAsync()).Id, request)).Require();

    [McpServerTool(Name = "link_media", UseStructuredContent = true)]
    [Description("Link a media asset to a project or skill. A project link needs a role: Hero (the lead image), " +
        "Gallery or Thumbnail.")]
    public static async Task<MediaDto> LinkMedia(
        MediaService media, CurrentUser user,
        [Description("The media id.")] Guid mediaId,
        [Description("What the target id names.")] MediaTargetKind targetKind,
        [Description("The project or skill id.")] Guid targetId,
        [Description("Required for a project link; ignored otherwise.")] MediaRole? role = null,
        [Description("Optional note for a skill link.")] string? note = null)
    {
        var ownerId = (await user.GetAsync()).Id;
        var result = targetKind switch
        {
            MediaTargetKind.Project when role is MediaRole r => await media.LinkToProjectAsync(ownerId, mediaId, targetId, r),
            MediaTargetKind.Project => OpResult<MediaDto>.Invalid("A role is required to link media to a project."),
            MediaTargetKind.Skill => await media.LinkToSkillAsync(ownerId, mediaId, targetId, note),
            _ => OpResult<MediaDto>.Invalid($"Unknown target kind {targetKind}."),
        };
        return result.Require();
    }

    [McpServerTool(Name = "unlink_media", UseStructuredContent = true)]
    [Description("Remove a media asset's link to a project or skill. The media itself is kept.")]
    public static async Task<MediaDto> UnlinkMedia(
        MediaService media, CurrentUser user,
        [Description("The media id.")] Guid mediaId,
        [Description("What the target id names.")] MediaTargetKind targetKind,
        [Description("The project or skill id.")] Guid targetId) =>
        (await media.UnlinkAsync((await user.GetAsync()).Id, mediaId, targetKind, targetId)).Require();
}
