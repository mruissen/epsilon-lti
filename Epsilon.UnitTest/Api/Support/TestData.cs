using Epsilon.Abstractions;
using Epsilon.Host.WebApi.Data;

namespace Epsilon.UnitTest.Api.Support;

/// <summary>
/// A small, fixed data set, so tests can assert on exact values.
/// </summary>
public static class TestData
{
    public const int CourseId = 500;

    public const string TwoAxisDomain = "hbo-i-2018";
    public const string OneAxisDomain = "pd-2020-bsc";

    public const int AnalysisOutcome = 1001;
    public const int DesignOutcome = 1002;
    public const int SkillOutcome = 1003;
    public const int UnknownOutcome = 9999;

    public static readonly TestUser Alice = new TestUser(101, "Alice", "alice@student.test");
    public static readonly TestUser Bob = new TestUser(102, "Bob", "bob@student.test");
    public static readonly TestUser Teacher = new TestUser(201, "Tess", "tess@teacher.test");

    public static void Seed(ApplicationDbContext context)
    {
        var (domains, outcomes) = CreateLearningDomains();
        context.LearningDomains.AddRange(domains);
        context.LearningDomainOutcomes.AddRange(outcomes);
        context.SaveChanges();
    }

    public static (LearningDomain[] Domains, LearningDomainOutcome[] Outcomes) CreateLearningDomains()
    {
        var analysis = Type("analysis", "Analysis & Advice", "A", 1);
        var design = Type("design", "Design", "D", 2);
        var software = Type("software", "Software", "S", 1);
        var skill = Type("skill", "Personal leadership", "PL", 1);
        var levelOne = Type("level-1", "Level one", "L1", 0, "8EAADB");
        var levelTwo = Type("level-2", "Level two", "L2", 1, "A8D08D");

        var twoAxis = new LearningDomain
        {
            Id = TwoAxisDomain,
            RowsSet = Set(design, analysis),
            ColumnsSet = Set(software),
            ValuesSet = Set(levelOne, levelTwo),
        };
        var oneAxis = new LearningDomain
        {
            Id = OneAxisDomain,
            RowsSet = Set(skill),
            ValuesSet = Set(levelOne, levelTwo),
        };

        var outcomes = new[]
        {
            Outcome(AnalysisOutcome, "Analyse requirements", twoAxis, analysis, software, levelTwo),
            Outcome(DesignOutcome, "Design architecture", twoAxis, design, software, levelOne),
            Outcome(SkillOutcome, "Lead yourself", oneAxis, skill, null, levelTwo),
        };

        return (new[] { twoAxis, oneAxis, }, outcomes);
    }

    /// <summary>Course enrollment as returned by the Canvas REST API.</summary>
    public static object CourseEnrollment(TestUser user, string type = "StudentEnrollment")
    {
        return new { id = user.Id * 10, type, user = user.ToCanvas(), };
    }

    /// <summary>Enrollment with a term as returned by the Canvas GraphQL API.</summary>
    public static object TermEnrollment(int courseId, string termId, string? startAt, string? endAt)
    {
        return new { course = new { _id = $"{courseId}", term = new { _id = termId, name = $"Term {termId}", startAt, endAt, }, }, };
    }

    /// <summary>Enrollment with submissions as returned by the Canvas GraphQL API.</summary>
    public static object SubmissionEnrollment(int courseId, params object[] submissions)
    {
        return new { _id = $"{courseId}", course = new { _id = $"{courseId}", name = $"Course {courseId}", submissionsConnection = new { nodes = submissions, }, }, };
    }

    /// <summary>Submission with a single attempt.</summary>
    public static object Submission(string assignment, string submittedAt, params (int Outcome, double? Points)[] grades)
    {
        return Submission(assignment, new[] { (submittedAt, grades), });
    }

    /// <summary>Submission with multiple attempts, where the rubric consists of the outcomes of the first attempt.</summary>
    public static object Submission(string assignment, (string SubmittedAt, (int Outcome, double? Points)[] Grades)[] attempts)
    {
        return new
        {
            assignment = new
            {
                _id = assignment,
                name = assignment,
                htmlUrl = $"https://canvas.test/assignments/{assignment}",
                rubric = new { criteria = attempts[0].Grades.Select(static g => new { outcome = CanvasOutcome(g.Outcome), }), },
            },
            submissionHistoriesConnection = new
            {
                nodes = attempts.Select(static (a, index) => new
                {
                    attempt = index + 1,
                    submittedAt = a.SubmittedAt,
                    rubricAssessmentsConnection = new
                    {
                        nodes = new[]
                        {
                            new
                            {
                                assessmentRatings = a.Grades.Select(static g => new
                                {
                                    points = g.Points,
                                    criterion = new { masteryPoints = 3.0, outcome = CanvasOutcome(g.Outcome), },
                                }),
                            },
                        },
                    },
                }),
            },
        };
    }

    private static object CanvasOutcome(int id)
    {
        return new { _id = $"{id}", title = "Outcome", masteryPoints = 3.0, };
    }

    private static LearningDomainType Type(string id, string name, string shortName, int order, string? color = null)
    {
        return new LearningDomainType { Id = id, Name = name, ShortName = shortName, Order = order, HexColor = color, };
    }

    private static LearningDomainTypeSet Set(params LearningDomainType[] types)
    {
        return new LearningDomainTypeSet { Id = Guid.NewGuid(), Types = types.ToList(), };
    }

    private static LearningDomainOutcome Outcome(
        int id,
        string name,
        LearningDomain domain,
        LearningDomainType row,
        LearningDomainType? column,
        LearningDomainType value
    )
    {
        return new LearningDomainOutcome
        {
            Id = id,
            TenantId = Guid.NewGuid(),
            Name = name,
            Description = $"{name} description",
            Domain = domain,
            Row = row,
            Column = column,
            Value = value,
        };
    }
}
