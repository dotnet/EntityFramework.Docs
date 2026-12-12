using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace EFQuerying.ComplexQuery;

internal class Program
{
    private static async Task Main(string[] args)
    {
        using (var context = new BloggingContext())
        {
            #region Join
            var query = from photo in context.Set<PersonPhoto>()
                        join person in context.Set<Person>()
                            on photo.PersonPhotoId equals person.PhotoId
                        select new { person, photo };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region JoinComposite
            var query = from photo in context.Set<PersonPhoto>()
                        join person in context.Set<Person>()
                            on new { Id = (int?)photo.PersonPhotoId, photo.Caption }
                            equals new { Id = person.PhotoId, Caption = "SN" }
                        select new { person, photo };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region GroupJoin
            var query = from b in context.Set<Blog>()
                        join p in context.Set<Post>()
                            on b.BlogId equals p.BlogId into grouping
                        select new { b, grouping };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region GroupJoinComposed
            var query = from b in context.Set<Blog>()
                        join p in context.Set<Post>()
                            on b.BlogId equals p.BlogId into grouping
                        select new { b, Posts = grouping.Where(p => p.Content.Contains("EF")).ToList() };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region SelectManyConvertedToCrossJoin
            var query = from b in context.Set<Blog>()
                        from p in context.Set<Post>()
                        select new { b, p };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region SelectManyConvertedToJoin
            var query = from b in context.Set<Blog>()
                        from p in context.Set<Post>().Where(p => b.BlogId == p.BlogId)
                        select new { b, p };

            var query2 = from b in context.Set<Blog>()
                         from p in context.Set<Post>().Where(p => b.BlogId == p.BlogId).DefaultIfEmpty()
                         select new { b, p };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region SelectManyConvertedToApply
            var query = from b in context.Set<Blog>()
                        from p in context.Set<Post>().Select(p => b.Url + "=>" + p.Title)
                        select new { b, p };

            var query2 = from b in context.Set<Blog>()
                         from p in context.Set<Post>().Select(p => b.Url + "=>" + p.Title).DefaultIfEmpty()
                         select new { b, p };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region GroupBy
            var query = from p in context.Set<Post>()
                        group p by p.AuthorId
                        into g
                        select new { g.Key, Count = g.Count() };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region GroupByFilter
            var query = from p in context.Set<Post>()
                        group p by p.AuthorId
                        into g
                        where g.Count() > 0
                        orderby g.Key
                        select new { g.Key, Count = g.Count() };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            #region LeftJoin
            var query = from b in context.Set<Blog>()
                        join p in context.Set<Post>()
                            on b.BlogId equals p.BlogId into grouping
                        from p in grouping.DefaultIfEmpty()
                        select new { b, p };
            #endregion
        }

        using (var context = new BloggingContext())
        {
            await context.Database.EnsureDeletedAsync();
            await context.Database.EnsureCreatedAsync();
        }

        using (var context = new BloggingContext())
        {
            #region LeftJoinOperator
            var query = context.Set<Person>()
                .LeftJoin(
                    context.Blogs,
                    person => person.PersonId,
                    blog => blog.OwnerId,
                    (person, blog) => new { person.Name, Url = blog == null ? null : blog.Url });
            #endregion

            await PrintAsync(query);
        }

        using (var context = new BloggingContext())
        {
            #region FullJoin
            var query = context.Set<PersonPhoto>()
                .FullJoin(
                    context.Set<Person>(),
                    photo => (int?)photo.PersonPhotoId,
                    person => person.PhotoId,
                    (photo, person) => new
                    {
                        Caption = photo == null ? null : photo.Caption,
                        Name = person == null ? null : person.Name
                    });
            #endregion

            await PrintAsync(query);
        }

        using (var context = new BloggingContext())
        {
            #region GroupJoinFirstOrDefault
            var query = context.Set<Person>()
                .GroupJoin(
                    context.Blogs,
                    person => person.PersonId,
                    blog => blog.OwnerId,
                    (person, blogs) => new
                    {
                        person.Name,
                        Blog = blogs.Select(b => new { b.Url, b.Rating }).FirstOrDefault()
                    });
            #endregion

            await PrintAsync(query);
        }

        using (var context = new BloggingContext())
        {
            #region GroupByTopRowPerGroup
            var query = context.Posts
                .GroupBy(p => p.BlogId)
                .Select(g => g.OrderByDescending(p => p.Rating).First())
                .Select(p => new { p.Blog.Url, p.Title, p.Rating });
            #endregion

            await PrintAsync(query);
        }

        using (var context = new BloggingContext())
        {
            #region MaxByMinBy
            var blogWithMostPosts = await context.Blogs.MaxByAsync(b => b.Posts.Count());
            var lowestRatedPost = await context.Posts.MinByAsync(p => p.Rating);
            #endregion

            Console.WriteLine($"MaxBy: {blogWithMostPosts!.Url}, MinBy: {lowestRatedPost!.Title}");
            Console.WriteLine();
        }

        using (var context = new BloggingContext())
        {
            #region ListExists
            var query = context.Posts
                .Where(p => p.Tags.Exists(t => t.TagId == "opinion"))
                .Select(p => p.Title);
            #endregion

            await PrintAsync(query);
        }

        using (var context = new BloggingContext())
        {
            #region ByteArrayAny
            var query = context.Set<PersonPhoto>()
                .Where(p => p.Photo.Any())
                .Select(p => p.Caption);
            #endregion

            await PrintAsync(query);
        }
    }

    private static async Task PrintAsync<T>(IQueryable<T> query)
    {
        Console.WriteLine(query.ToQueryString());
        foreach (var row in await query.ToListAsync())
        {
            Console.WriteLine(row);
        }

        Console.WriteLine();
    }
}