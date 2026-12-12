using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace SqlServer.FullTextSearch;

public static class FullTextSearchSample
{
    public static async Task Run()
    {
        Console.WriteLine("=== Full-text table-valued functions (SQL only) ===");
        await using var context = new FullTextSearchContext();

        await FreeTextTable(context);
        await FreeTextTableColumn(context);
        await FreeTextTableColumns(context);
        await ContainsTable(context);
        await TopN(context);
        await LanguageTerm(context);
    }

    private static async Task FreeTextTable(FullTextSearchContext context)
    {
        #region FreeTextTable
        var results = await context.Articles
            .Join(
                context.Articles.FreeTextTable<Article, int>("veggies", topN: 10),
                a => a.Id,
                ftt => ftt.Key,
                (a, ftt) => new { Article = a, ftt.Rank })
            .OrderByDescending(r => r.Rank)
            .ToListAsync();

        foreach (var result in results)
        {
            Console.WriteLine($"Article {result.Article.Id} with rank {result.Rank}");
        }
        #endregion
    }

    private static async Task FreeTextTableColumn(FullTextSearchContext context)
    {
        #region FreeTextTableColumn
        var results = await context.Articles
            .Join(
                context.Articles.FreeTextTable<Article, int>("veggies", a => a.Contents),
                a => a.Id,
                ftt => ftt.Key,
                (a, ftt) => new { Article = a, ftt.Rank })
            .OrderByDescending(r => r.Rank)
            .ToListAsync();
        #endregion
    }

    private static async Task FreeTextTableColumns(FullTextSearchContext context)
    {
        #region FreeTextTableColumns
        var results = await context.Articles
            .Join(
                context.Articles.FreeTextTable<Article, int>("veggies", a => new { a.Title, a.Contents }),
                a => a.Id,
                ftt => ftt.Key,
                (a, ftt) => new { Article = a, ftt.Rank })
            .OrderByDescending(r => r.Rank)
            .ToListAsync();
        #endregion
    }

    private static async Task ContainsTable(FullTextSearchContext context)
    {
        #region ContainsTable
        var results = await context.Articles
            .Join(
                context.Articles.ContainsTable<Article, int>("veggies OR fruits"),
                a => a.Id,
                ctt => ctt.Key,
                (a, ctt) => new { Article = a, ctt.Rank })
            .OrderByDescending(r => r.Rank)
            .ToListAsync();
        #endregion
    }

    private static async Task TopN(FullTextSearchContext context)
    {
        #region TopN
        var results = await context.Articles
            .Join(
                context.Articles.FreeTextTable<Article, int>("veggies", a => a.Contents, topN: 10),
                a => a.Id,
                ftt => ftt.Key,
                (a, ftt) => new { Article = a, ftt.Rank })
            .OrderByDescending(r => r.Rank)
            .ToListAsync();
        #endregion
    }

    private static async Task LanguageTerm(FullTextSearchContext context)
    {
        #region LanguageTerm
        var results = await context.Articles
            .Join(
                context.Articles.FreeTextTable<Article, int>("veggies", a => a.Contents, languageTerm: "English"),
                a => a.Id,
                ftt => ftt.Key,
                (a, ftt) => new { Article = a, ftt.Rank })
            .ToListAsync();
        #endregion
    }
}
