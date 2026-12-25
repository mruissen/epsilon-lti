# Epsilon

Epsilon is an application for students from Fontys HBO-ICT education that are following open innovation.
These students usually have a personal course within Canvas (from Instructure), which contains all of their study submissions and acts as a portfolio of sorts.
During each semester, it is requested to take note of all KPI's which have been proven.
![epsilon](https://github.com/tpcly/epsilon-lti/assets/44571222/dcfb9f8d-f6c3-43fb-8ab5-9ff8628c9d62)


## Settings

Every container only gets its own settings. Copy these files next to the docker-compose file and fill them in.
Replace `production` with `staging` or `development` for the other docker-compose files.

| Example                 | Copy to                    | Used by  |
| ----------------------- | -------------------------- | -------- |
| `.env.example`          | `.env.production`          | API      |
| `.env.frontend.example` | `.env.production.frontend` | Frontend |
| `.env.db.example`       | `.env.production.db`       | Database |

## Database user

The API uses its own database user instead of `root`. MariaDB creates that user when it starts with an empty data folder.
For a database that already exists, create it once with the name and password from the settings:

```sql
CREATE USER 'epsilon'@'%' IDENTIFIED BY '<DB_PASSWORD>';
GRANT ALL PRIVILEGES ON `Epsilon`.* TO 'epsilon'@'%';
```

`MARIADB_ROOT_PASSWORD` is only read for a new database as well. Change the password of an existing `root` user with `ALTER USER`.

## Contributors

<a href = "https://github.com/tpcly/epsilon-lti/graphs/contributors">
  <img src = "https://contrib.rocks/image?repo=tpcly/epsilon-lti"/>
</a>

---

Want to join the list by fixing bugs, enhancing or adding functionality or simply have a look at the source code?
Have a look at our Wiki page [here]() to learn more about contributing.

## License

Epsilon is licensed under the terms of GPL v3. See [LICENSE](LICENSE) for details.
It contains source code from other projects, which are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
