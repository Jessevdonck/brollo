# Brollo web page

The search page, made with [Angular](https://angular.dev).

```
npm install
npm start        # http://localhost:4200, passes /api on to the API on port 5210
npm test
npm run build    # writes the page to the API, which then serves it on http://localhost:5210
```

## Where to find what

| Folder in `src/app` | Content                                                                |
| ------------------- | ---------------------------------------------------------------------- |
| `library`           | Talks to the API: the data types, addresses and the progress of a scan |
| `search`            | The page with the search bar and the grid of results                   |
| `people`            | The pages to name people and to correct groups                         |
| `folder`            | Chooses the folder with photos and videos                              |
| `viewer`            | Shows one photo or video in full                                       |
| `scan-status`       | The button to look for new files, with the progress of a scan          |
| `theme`             | Switches between light and dark                                        |
| `shared`            | Small helpers                                                          |

## The Angular ideas used here

- **Component**: a piece of the page with its own class (`.ts`), template (`.html`) and style (`.css`). The style
  only applies to that component. `imports` lists the other components its template uses. These are "standalone"
  components, so there are no `NgModule` classes like in older examples.
- **Signal**: a value that knows who uses it. Read it by calling it, such as `query()`. When it changes, Angular
  updates the parts of the page that read it. `computed` derives one signal from others. `linkedSignal` does the
  same but can also be changed, until its source changes.
- **`effect`**: runs code when a signal it reads changes, such as searching again when a scan ends.
- **`input` and `output`**: how a parent passes a value to a child (`[query]="query()"`) and how the child reports
  something back (`(searched)="search($event)"`). `model` is both at once: `[(index)]="opened"`.
- **Service**: a class without a page, marked `@Injectable`. Angular makes one and shares it. Classes ask for it with
  `inject(ScanMonitor)`.
- **`httpResource`**: loads data for a signal. When the query changes, it cancels the old request and starts a new one.
- **Router**: links the address to a component. The search is in the address (`?q=forest`), so the back button and
  reloading work.
- **Template blocks**: `@if` and `@for` show or repeat a part of the template. `track` tells `@for` which item is which.
- **Pipe**: formats a value in a template, such as `{{ seconds | duration }}`.
